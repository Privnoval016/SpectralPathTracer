# Scene system

Traced objects are components on ordinary GameObjects. They don't render through Unity's meshes. They register
themselves, and once per frame `SceneCompiler` turns them into flat GPU buffers that Generate, Intersect, Shade and Shadow read.

```mermaid
flowchart LR
    subgraph EDIT["In the scene"]
        shapes["TracedSphere, TracedPlane, TracedQuad,<br/>TracedPrism, TracedBox, TracedGem,<br/>TracedMesh components on GameObjects"]
        mats["SpectralMaterial assets<br/>albedo, emission,<br/>optional measured spectra"]
        sky["Sky component<br/>zenith, horizon, ground colors"]
        emit["Emitter component<br/>on a shape: blackbody, measured,<br/>lines or color light at a luminance"]
    end

    reg["TracedRegistry<br/>enabled shapes and skies,<br/>Version bumps on an object or asset add, remove or edit"]

    subgraph FRAME["SceneCompiler.TryUpdate, every frame, in order"]
        skyp["SceneSky<br/>picks the one enabled sky,<br/>refits its spectra when its colors change"]
        changes["SceneChanges<br/>Version, any shape, beam or volume<br/>transform, any EmitterState changed?"]
        build["SceneCompiler.Rebuild<br/>one record per shape"]
        mattab["MaterialTable<br/>deduplicates materials, an emitter<br/>gets its own entry, each Surface packs its BSDF,<br/>spectra and lines into SpectrumPool,<br/>bakes albedo textures (TextureTable)"]
        lighttab["LightTable<br/>each emissive shape's TryGetLight,<br/>warns once for one it can't sample,<br/>pick chances by power (AliasTable)"]
        wave["WavelengthTable<br/>eye weights mixed with the scene's light<br/>by Light Share, as a CDF"]
    end

    subgraph GPU["GPU buffers"]
        objs["objects<br/>Quadric, WorldToLocal, Type, MaterialIndex,<br/>LightId, PlaneStart, PlaneCount,<br/>MeshNodeStart"]
        ptab["planes<br/>(n, h) per convex face, in local space"]
        meshtab["mesh tables (cp-82)<br/>BVH nodes, triangles as corner indices,<br/>positions and normals in local space"]
        mtab["materials<br/>sigmoid coefficients, Albedo, Emission, Type,<br/>measured table indices"]
        stab["spectra<br/>measured and blackbody spectra,<br/>95 values each"]
        lines["lines<br/>Gaussian lines, (center, sigma, peak, 0)"]
        tex["albedo texture arrays<br/>linear colors and sigmoid coefficients,<br/>1024 by 1024 per slice"]
        cdf["wavelength CDF<br/>23,501 values from 0 to 1"]
        ltab["lights<br/>ShapeToWorld, Shape, ObjectIndex, Area,<br/>PickProbability, MaterialIndex<br/>(shapes and beams)"]
        atab["light alias table<br/>Threshold, Alias per column"]
        vtab["fog volumes (cp-62, cp-63)<br/>WorldToLocal, Shape (box or sphere),<br/>Extinction sigma_t per meter, Albedo, Anisotropy g"]
    end

    shapes -- "OnEnable, OnDisable, OnValidate" --> reg
    mats -- "OnValidate" --> reg
    sky --> reg
    emit -- "OnEnable, OnDisable, OnValidate" --> reg
    emit -- "values compared every frame" --> changes
    reg --> skyp
    reg --> changes
    changes -- "changed" --> build
    build -- "IndexFor(shape)" --> mattab
    build --> objs
    build -- "AddPlanes" --> ptab
    ptab -- "SceneBuffers.Bind" --> kernels
    build -- "AddMesh, a tree per mesh<br/>built once (MeshBvh)" --> meshtab
    meshtab -- "SceneBuffers.Bind" --> kernels
    build -- "Add(shape, emits)" --> lighttab
    lighttab -- "LightId" --> objs
    lighttab --> ltab
    lighttab --> atab
    atab -- "SceneBuffers.Bind" --> kernels
    ltab -- "SceneBuffers.Bind" --> kernels
    build -- "FogVolume.Volume" --> vtab
    vtab -- "SceneBuffers.Bind" --> kernels
    mattab --> mtab
    mattab -- "resampled to 5 nm" --> stab
    mattab -- "an emitter's lines" --> lines
    mattab -- "baked once per texture version" --> tex
    tex -- "SceneBuffers.Bind" --> kernels
    lines -- "SceneBuffers.Bind" --> kernels
    mattab -- "emission at each nm" --> wave
    skyp -- "radiance at each nm" --> wave
    wave --> cdf
    objs -- "SceneBuffers.Bind" --> kernels["Generate, Intersect, Shade and Shadow"]
    mtab -- "SceneBuffers.Bind" --> kernels
    stab -- "SceneBuffers.Bind" --> kernels
    cdf -- "SceneBuffers.Bind" --> kernels
    skyp -- "sky colors and spectra in the frame constants" --> kernels
    build -- "rebuilt" --> reset["accumulation restarts"]
    skyp -- "colors changed" --> reset
    wave -- "new distribution" --> reset
```

| Piece | Role |
|---|---|
| `TracedShape` | Base component. Registers itself, holds the material, and answers `WorldQuadric`, `WorldToShape` and `TryGetLight`, so the compiler and the light table never check shape types. |
| `TracedQuadric` | Spheres and planes. Turns a local $Q$ into world space with $M^{-\top} Q M^{-1}$. |
| `TracedConvex` | Convex solids, the points inside all of their planes. Each adds its faces as $(n, h)$ in local space (`AddPlanes`), and the GPU clips the ray against them (`Shapes/Convex.hlsl`, the slab test). `TracedPrism` is an isosceles triangle (base `Side`, `ApexAngle`, 60 by default) extruded along z, `TracedBox` a box (cp-42). `TracedGem` is a round brilliant, 73 planes at Tolkowsky's proportions built ring by ring (cp-70). |
| `PlaneTable` | Every convex shape's planes in one table; objects point into it with `PlaneStart` and `PlaneCount`. |
| `TracedMesh` | A triangle mesh in its GameObject's local space (cp-82). From cp-77 its texture coordinates come from the mesh itself (`UvMapping.Mesh`), stored in the spare w of each vertex's position (u) and normal (v), so textured models from other tools keep their mapping. Its `Mesh` must be readable (and 32-bit indexed past 65,535 vertices). `AddMesh` returns its root node, or -1 for an unreadable mesh, which then traces nothing. Meshes can't be lamps. |
| `MeshBvh` | One mesh's BVH, built once per mesh on the CPU and cached. Binned SAH with 16 bins per axis. Each cut costs $1 + (A_L N_L + A_R N_R)/A$, and a run becomes a leaf when no cut beats its triangle count and it has at most 16. Triangles are reordered so each leaf is one run. The dragon gets 132,983 nodes, depth 20, at most 6 triangles per leaf. |
| `MeshTable` | Every mesh's nodes, triangles, positions and normals in four tables, each mesh's indices shifted past the ones before it. The GPU walks a tree with a stack (`Shapes/Mesh.hlsl`), nearer child first, and tests triangles with the watertight test of Woop, Benthin and Wald (2013). |
| `LightPulse` | The light pulse every lamp emits at time 0 (cp-78), and the moment a frame shows. It has `Elapsed` meters of travel, a `Window` around it, and `AtCamera`, which counts the last leg to the camera (the raw arrival time) instead of when light reaches each point. While one is enabled, `RenderParams` forces Light Tracing, since only light paths carry their time from the lamp. Timeline animates `Elapsed`. |
| `TracedQuad` | Divides by its `Size` after `worldToLocal`, so the GPU always tests the unit square. |
| `Emitter` | Replaces its shape's material emission with a blackbody at a temperature, a measured spectrum, a `LineSpectrum`'s lines or a color, all at luminance $Y$ = Strength. A component, so Timeline can animate it. `SetLight` swaps the whole light at once, which the `LightSwitcher` tool uses. |
| `EmitterState` | Every value an emitter's light depends on, as an equatable struct. Timeline writes fields without `OnValidate`, so the compiler compares these every frame, like transforms. |
| `UvMapping` | How each shape turns a hit into texture coordinates (the quad's unit square, a sphere's longitude and latitude, a plane repeating once per unit), stored on its GPU object since spheres and planes are both quadrics there. |
| `TextureTable` | Bakes each readable albedo texture once per version into two `Texture2DArray` slices (linear colors, sigmoid coefficients) at the generated `AlbedoTextures.Size`; an unreadable texture warns once and renders untextured. |
| `BeamEmitter` | A collimated beam along its forward axis (cp-54). It needs an `Emitter`, whose Strength is the beam's irradiance, and a `Size` for the aperture. It's a light with no shape, so the camera never hits it and `LightTable` adds its `GpuLight` as `LightShape.Beam`. |
| `Sky` | The scene's environment: zenith, horizon and ground colors, or from cp-83 an equirectangular HDR photo (`Environment`, with a strength and a rotation). `EnvironmentMap` bakes the photo once into per-texel colors and unbounded sigmoid fits (shape, scale, times D65 on the GPU, like an RGB lamp). `Sky.hlsl` blends the four texels around a direction as spectra. From cp-84 `EnvironmentMap` also builds sampling tables (a CDF per row over its texels and one over rows, weighted by luminance times $\sin\theta$), so next-event estimation can aim at the photo's bright parts. `SkyColors` is the value type the compiler compares and `SceneSky` reads. With no `Sky`, `SkyColors.Default` is used. |
| `SpectralMaterial` | The material asset: albedo color, an optional measured reflectance or texture, a `Surface` for how it scatters, and an emission color, strength and optional measured spectrum. |
| `FogVolume` | A unit cube or sphere of homogeneous fog (see below). It registers like a shape but isn't an object, and `VolumeTable` uploads it. |
| `TracedRegistry` | Static, data only. Moving a transform doesn't bump `Version`, which is why the compiler also compares matrices. |
| `SceneCompiler` | Runs the parts below in order each frame, builds one object record per shape, and imports every table for the render graph. |
| `SceneChanges` | Remembers the last build's version, the shapes' transforms and emitter states, each beam's transform and emitter state, and each fog volume's transform, compared exactly, so a slow animation never skips a rebuild. |
| `MaterialTable` | Deduplicates materials into one table (a shape with an emitter gets its own entry). Every color becomes sigmoid coefficients through `SigmoidTable`, each material's `Surface` packs its BSDF type into the entry, and `EmissionAt` evaluates any entry's light on the CPU the way Shade does. |
| `Surface` | How a material scatters, a `[SerializeReference]` field on `SpectralMaterial` picked from a dropdown (`SubclassPickerDrawer`). `LambertSurface` (also what an empty field means), `MirrorSurface` (cp-41), `GlassSurface` (cp-43; from cp-48 an `IndexModel` (Cauchy, Abbe or catalog Sellmeier) tabulated into the spectrum pool with $n_d$ in `SurfaceParams.x` and the table in `y`, and an absorption distance in `w` for Beer-Lambert color), `ThinFilmSurface` (cp-72, a soap film with air on both sides, its index and thicknesses in `SurfaceParams`), `GratingSurface` (cp-74, a reflective grating, its groove spacing, pattern and order shares in `SurfaceParams`, the direction across its grooves found per hit in `GrooveAcross`) and `MetalSurface` (cp-45, its measured n and k added to the spectrum pool, their table indices in `SurfaceParams.xy`) each write their own part of the GPU entry in `Pack(ref entry, spectra)`, so the table never switches on material kind. |
| `EmissionResolver` | Turns a material's or an emitter's light into a color and, when it has one, a resampled table or lines. The inspectors' previews call it too, so they can't disagree with the render. |
| `SpectrumPool` | The measured spectra (95 values each) and spectral lines that material entries point into, with the CPU twins of the shader's lookups. |
| `SceneSky` | Picks the one enabled sky, comparing its colors every frame since a color edit bumps no version, and refits their spectra when they change. |
| `WavelengthTable` | The wavelength distribution spectral paths draw from: the eye's weights mixed with every shape's emission and the sky by Light Share, uploaded as a CDF of 23,500 bins. Smooth lights are read at each nm; lines are integrated into their bins exactly. Rebuilt only when the light or the share changes. |
| `LightTable` | The lights next-event estimation can sample. Each emissive shape answers `TryGetLight` with its unit form to world, its `LightShape` and its world area (a quad's $\lvert c_0 \times c_1 \rvert$, a sphere's $4\pi r^2$). A stretched sphere can't be sampled evenly, so it stays out and warns once, and planes stay out silently. Both are still found by bounces. Each light's pick chance is $0.9\,\Phi_i/\sum\Phi + 0.1/N$ with luminance power $\Phi = \pi A Y$, built into an `AliasTable` (cp-38). |
| `AliasTable` | Turns a list of probabilities into $N$ columns of `{Threshold, Alias}` with Vose's $O(N)$ method and owns their buffer, so the GPU picks in constant time with one random number. |
| `GrowableBuffer<T>` | A persistent structured buffer that doubles its capacity when an upload outgrows it. |
| `SceneBuffers` | The tables imported for one frame. `Declare` adds the reads to a pass and `Bind` sets every table that `SceneData.hlsl` declares. |
| `GpuData/` | The GPU records. `LightId` is the shape's row in the light table, or -1 when it isn't a light. A material's table indices are -1 unless it has a measured spectrum. |

Emission is front-face only, and a sky with black colors turns the open Cornell box into the classic closed look.

## Fog volumes (cp-62)

A `FogVolume` is a unit cube or a sphere of diameter 1, placed and scaled by its transform, filled with homogeneous fog of
extinction $\sigma_t$ per meter. Volumes aren't objects and are never hit. `VolumeTable` uploads them as `_Volumes`, and
`Media.hlsl` intersects every segment with each one analytically (a slab test or a quadratic in the volume's own space,
where the line's parameter is still world distance), clips the interval to the segment, and multiplies the light by
$e^{-\sum \sigma_i d_i}$. Every segment of every strategy does this: camera and light path bounces, the sky, NEE shadow
rays, light tracing's connections and joins. With no volumes the factor is exactly 1, so images without fog are
unchanged. The path's `MediumId` holds the material index of the glass it is inside, which time of flight reads
(`Paths/TimeOfFlight.hlsl`) to slow the pulse. `ShadeLight` sets it whenever a bounce enters glass.

### Scattering (cp-63)

A volume's Albedo is the share of extinction that scatters, $\sigma_s = \text{Albedo}\,\sigma_t$, and Anisotropy is its
Henyey-Greenstein $g$. Every path segment, camera or light, samples where the fog first scatters it (`SampleScatter`): each
volume draws its own exponential distance $t_0 - \ln(1-u)/\sigma_s$ inside its interval, and the earliest wins, which is
exactly the combined fog even where volumes overlap. Absorption stays analytic (`Transmittance` and `OpticalDepths`), so a
scattering path is weighted by $e^{-\sigma_a t}$ and fog with albedo 0 never scatters, exactly as in cp-62. A point where a
path scatters is a vertex like a surface: `Paths/Scatterer.hlsl` gives NEE, light tracing's camera connections, joins and the
MIS recursion one interface for both (the BSDF or the phase function, $|\cos|$ or 1, an offset origin or the point itself).
Light paths store fog vertices with `LightVertexFlags.InFog` and the volume in `ObjectIndex`. The MIS weights leave out the
free-flight distance pdfs, as pbrt's BDPT does; every strategy uses the same weights, so they still sum to 1 per path.

### Fog and glass (cp-63a, cp-67)

A path's `PathFlags.InGlass` flips whenever a bounce crosses a surface (`CrossSurface`), and free flight and absorption
skip fog while it's set (`SamplePathScatter`, `PathFlightWeight`). A fog volume can then overlap glass without filling it.
Shadow rays, camera connections and joins can't pass through glass, so they never need the flag.

### Spectral fog (cp-64)

A volume's WavelengthExponent $p$ makes its coefficients $\sigma(\lambda) = \sigma_{550}\,(550/\lambda)^p$ in every lane
(`FogLaneScale`): 0 is gray, about 1.3 haze, 4 Rayleigh. RGB mode puts its channels at the sRGB primaries' dominant
wavelengths (612, 549 and 465 nm). Each segment's scattering distance is sampled with one lane picked evenly from the
path's lanes, and every lane is weighted by $f_k / \overline{p}$, its light over the mean of all lanes' pdfs
(`PathFlightWeight`). That's spectral one-sample MIS. It is unbiased, never more than the lane count times $f_k/p_k$, and the same
in RGB and spectral mode. Fixed segments (shadow rays, camera connections, joins) take $e^{-\tau_t}$ per lane.

A volume's Placement says where its fog lives (cp-67): outside glass (the default), inside glass (milky water, cloudy gems)
or anywhere. Path segments use the path's flag, and fixed segments (shadow rays, camera connections, joins) use the flag of
the vertex they start from; one that leaves the glass is blocked anyway. The flag is a parity, so glass inside glass (a
marble in the water) reads as outside. Nested media would need priorities or a medium stack.

