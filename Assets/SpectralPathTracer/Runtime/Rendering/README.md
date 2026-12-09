# Runtime control flow

`PathTracerRenderer` records one frame into a render graph, and `PathTracerPass` is the thin URP adapter that calls it
and presents the result. The CPU only decides what runs. Every stage below is a compute kernel on the GPU, and each kernel
runs one thread per path (or per pixel).

```mermaid
flowchart TD
    subgraph CPU["CPU, once per frame (PathTracerRenderer)"]
        scene["SceneCompiler.TryUpdate<br/>rebuild GPU scene buffers if anything changed"]
        reset["Accumulation check<br/>restart the sums and the wave cursor if RenderParams changed<br/>or a tool asked for a restart"]
        constants["Frame constants<br/>uploaded once for every stage"]
        decide{"accumulating?<br/>not paused, below the sample target<br/>(a tool's override wins over the asset)"}
        plan["WaveScheduler.Plan<br/>waves that fit in the frame budget,<br/>from the smoothed ms per wave"]
        scene --> reset --> constants --> decide
        decide -- yes --> plan
    end

    subgraph LIGHT["GPU light phase, first in each wave unless Strategy is Path Tracing (cp-52)"]
        genlight["GenerateLight<br/>a lamp by power, a point and a cosine direction per slot,<br/>the camera path's wavelengths, beta = power / pick,<br/>the lamp point's splat ray to the camera"]
        lconnect0["Connect (depth 0)<br/>TestVisibility, then SplatVisible"]
        lisect["Intersect"]
        shadelight["ShadeLight<br/>store the vertex (or mark where the run ends),<br/>a splat ray from diffuse vertices,<br/>sample the bounce (no eta^2), roulette on beta / beta_0,<br/>MIS running numbers in Strategy MIS"]
        lconnect["Connect<br/>test this depth's rays to the pinhole,<br/>splat the visible ones into the image's splat buffer"]
        lmore{"another vertex?<br/>up to Max Light Vertices<br/>(Max Bounces in Strategy MIS)"}
        largs["Args"]
        lsums["SumLightVertices<br/>each slot's stored vertices<br/>into the per-depth light stats"]
        genlight --> lconnect0 --> lisect --> shadelight --> lconnect --> lmore
        lmore -- yes --> largs --> lisect
        lmore -- no --> lsums
    end

    subgraph WAVE["GPU, for each planned wave from the cursor, up to 2^18 paths each<br/>(twice in split screen: RGB, then spectral)"]
        gen["Generate<br/>camera ray, path state and wavelength per slot,<br/>queue A = every slot"]
        isect["Intersect<br/>nearest hit for each queued path"]
        shade["Shade<br/>add light (skipping lights the last shadow ray counted),<br/>queue a shadow ray toward a light point (NEE),<br/>sample the bounce,<br/>colors at the path's wavelengths in spectral mode,<br/>Russian roulette from depth 1,<br/>append survivors to the other queue"]
        more{"another bounce?"}
        args["Args<br/>survivor and shadow counts become the next dispatch sizes<br/>and survivors are added to the live path stats"]
        shadow["Shadow<br/>any-hit test of each shadow ray,<br/>add its light if nothing blocks it"]
        resolve["Resolve<br/>turn each path's lanes into a color<br/>(XYZ in spectral mode, RGB otherwise),<br/>times the camera weight,<br/>and add it to its pixel's sum, in that mode's buffer"]
        join["Join Vertices, Strategy MIS only<br/>join each camera vertex to its slot's light vertices,<br/>shadow test each, add the MIS-weighted light"]
        gen --> isect --> join --> shade --> more
        more -- yes --> args --> shadow --> isect
        more -- no --> resolve
    end

    plan --> genlight
    lsums --> gen
    gen -. "Strategy Light Tracing: no bounces" .-> resolve
    plan -. "Strategy Path Tracing" .-> gen
    resolve -- "next wave, or the next sample once the cursor wraps" --> gen
    resolve --> fold["Fold, once per frame after the last wave<br/>add the light paths' splats (fixed point uints)<br/>times the light weight<br/>to the sums and empty them, for each image"]
    fold --> readback["Read stats<br/>async readback of live paths per depth"]
    readback --> display
    decide -- no --> display
    display["Display<br/>pick the RGB or spectral image per pixel in split screen,<br/>sum / samples, XYZ to sRGB for spectral,<br/>exposure, gamut mapping and AgX when on, clamp, divider line<br/>(or the gray ramp or spectrum strip)"] --> capture["Captures, only when a tool asked<br/>async readback of the display (to sRGB)<br/>or of the sums (float means)"]
    capture --> present["Present<br/>letterboxed blit to the camera"]
```

| Stage | Threads | Reads | Writes |
|---|---|---|---|
| Generate | one per slot in the wave | frame constants, the wavelength CDF (scene buffers) | rays, path state, queue A, counters, dispatch args |
| GenerateLight | one per slot in the wave | frame constants, lights, alias table, materials | rays, light path state, queue A, counters, dispatch args, light stats (depth 0) |
| ShadeLight | one per queued light path (indirect) | hits, rays, light path state, scene, materials, lights | light vertices, light path state, rays, the other queue, splat rays |
| SumLightVertices (a second kernel in `ShadeLight.compute`) | one per slot in the wave | light vertices | light stats (depths 1 and up) |
| Connect (TestVisibility, SplatVisible) | one per slot in the wave, two dispatches | splat rays, scene objects | visibility flags, the image's splat buffer |
| Intersect | one per queued path (indirect) | rays, queue, scene objects | hits |
| Join Vertices (MIS only) | one per queued path (indirect) | rays, hits, path state, light vertices, scene | path radiance |
| Shade | one per queued path (indirect) | hits, rays, path state, scene, materials, lights, frame constants | path state, rays, the other queue, shadow rays, the shadow queue |
| Args | one | counters | dispatch args (bounce and shadow), counters, live path counts |
| Shadow | one per queued shadow ray (indirect) | shadow rays, the shadow queue, dispatch args, scene objects | path radiance |
| Resolve | one per slot in the wave | path state, frame constants | accumulation sums |
| Fold (in `Splat.compute`) | one per pixel | splat buffer | accumulation sums, splat buffer (zeroed) |
| Display | one per pixel | accumulation sums, frame constants | display texture |
| Captures | none (a copy) | display texture or accumulation sums | CPU memory, on request only |
| Present | raster blit | display texture | camera target |

## How the parallel parts fit

- Waves. Path memory is sized for $2^{18}$ slots, not for the image. One sample of every pixel takes two waves at Edit
  Mode's 960 by 540 and eight at 1920 by 1080. The time budget below decides how many run each frame.
- Queues. Paths die at different bounces (they escape or Russian roulette stops them). Shade appends the survivors to a
  fresh queue with an atomic add, so the next Intersect and Shade only launch threads for live paths. Two queues swap
  roles every bounce, so no kernel reads and appends the same list.
- Indirect dispatch. The survivor count only exists on the GPU. The one-thread Args kernel turns it into the next
  dispatch size, so the CPU never waits for the GPU between bounces.
- Next-event estimation (cp-37). Below the bounce cap, Shade picks a light from the scene's light table (by power
  through an alias table since cp-38, or evenly when Light Selection is Uniform) and a point on it (uniform on a quad,
  a uniform direction in the cone a sphere fills since cp-39). It writes a shadow ray carrying the light that point
  would add, $\beta f L_e \cos\theta_x / (p_\omega P(\ell))$. The pdf $p_\omega$ is per steradian for every light. It
  is $p_A d^2 / \cos\theta_y$ for a point picked by area and $1 / (2\pi(1 - \cos\theta_{\max}))$ for a direction in a
  sphere's cone. Shade does this before the bounce and roulette touch the throughput. The Shadow kernel runs after Args
  at each of those depths and adds the light when nothing lies between the two points. A path flag (`SampledLights`)
  remembers that the last vertex did NEE, so the next Shade skips emission from lights in the table and never counts a
  lamp twice. Depth 0, the sky and emissive planes always count, since NEE never samples them. The shadow queue's
  counter, args and count copy sit at the byte offsets in `QueueOffsets`. The devlog `Docs/Checkpoints/cp-37-nee.md`
  has the full math.
- Path inspector (cp-40). While `PathProbe.Pixel` is set, `FrameConstants._ProbePixel` names one pixel. Generate,
  Shade, Shadow and Resolve then write records for its paths into small persistent buffers (`ProbeRecorder`). The
  records hold each vertex's event and throughput, each shadow ray's target and whether it got through, and the pixel's
  spectrum in 5 nm bins. They are read back asynchronously only while probing, and the image is byte-identical either
  way.
- Accumulation. Resolve adds each sample to a per-pixel sum, and Display divides by the pixel's sample count. A change
  to the scene or to anything in `RenderParams` (camera, sizes, bounces, sky, AOV, spectral) restarts the sums.
  Exposure doesn't, because it applies after averaging.
- Splat buffer (cp-51). Light paths (Ch7) land on any pixel, so many threads add to one pixel at once. `Splat` in
  `Paths/Splat.hlsl` adds XYZ (RGB in RGB mode) as fixed point, 1024 steps per unit, with `InterlockedAdd` on three
  uints per pixel. Each splat is rounded stochastically, $\lfloor x + u \rfloor$, so the stored steps average to $x$
  exactly. They are clamped at $2^{24}$ steps so a frame's sum can't wrap. Integer sums come out the same in any order,
  so images stay byte-identical run to run. Fold adds the steps over 1024 to the sums once a frame and zeroes them,
  leaving the sample count alone. `SplatCheck` tests it with a million colliding threads. The devlog
  `Docs/Checkpoints/cp-51-splat-buffer.md` has the math.
- Light paths (cp-52). Unless Strategy is Path Tracing, every wave starts with a light phase. Slot $i$'s light path
  leaves a lamp picked by power, from a uniform point in a cosine direction, carrying $\beta_0 = L_e\pi A/P$, the
  lamp's power over its pick. Its wavelengths come from the same `DrawWavelengths(pixel, sample)` as the camera path's,
  and every other number comes from the light stream (top 8 bits 1). ShadeLight stores each vertex in the slot's own
  run of `MaxLightVertices`. A vertex is 112 B (`GpuLightVertex`) and holds the position, object index, facing normal,
  flags, incoming direction, depth, uv, the lanes still carried, the arriving throughput, and the MIS running numbers
  `MisVcm` and `MisVc`. ShadeLight then samples the BSDF in importance mode (refraction skips $\eta^2$, since a light
  path carries power) and rolls roulette on $\beta/\beta_0$. A run ends at the first depth its path never reached,
  marked with depth 0 (cp-59), so a vertex left by an earlier wave never counts. `SumLightVertices`, a second kernel in
  ShadeLight's file, walks each run after the light phase and adds the vertices to the per-depth light stats. The light
  furnace (`Tools/README.md`) checks the throughput at every depth. ShadeLight keeps to 6 UAVs, because on Metal a
  ShadeLight with 7 silently dropped writes.
- Connecting to the camera (cp-53). Every diffuse light vertex, and each lamp point, projects onto the image
  (`ProjectToCamera`) and becomes a splat ray carrying $\beta f |\cos\theta_v|\cos\theta_c W_e/d^2$, with the pinhole's
  $W_e = 1/(A\cos^4\theta)$. `SampleColor` converts it to the sums' color (it is Resolve's own conversion, with this
  connection's lane share). No $1/N$ is needed, since one light path per pixel per sample cancels the per-pixel
  importance's $N_{pix}$. Connect runs over every slot after each light depth. `TestVisibility` marks rays stamped with
  this depth that reach the pinhole, and `SplatVisible` splats them. Strategy Light Tracing skips the camera's bounce
  loop, so the image is the light paths alone, and it equals path tracing (Cornell to 4 decimals). Glass, mirrors and
  the sky are black in it.
- Strategies (cp-58). `Strategy` picks which estimators make the image: Path Tracing, Light Tracing, Sum or Average.
  Each is unbiased alone, so Sum doubles any light both find (MirrorBox's walls 1.9988x) but leaves alone light only
  camera paths find (the mirror and glass 1.0000x). Average halves both, which fixes the walls and halves the mirror
  (0.5000x). `RenderParams` turns the strategy into `CameraWeight`, applied in Resolve, and `LightWeight`, applied in
  Fold. Both are 1 except 0.5 for Average. Correct weights must sum to 1 path by path, which is what MIS computes.
- Light pulse (cp-78). While a `LightPulse` is enabled, `RenderParams.Pulse` (a `PulseGate`) is on, the strategy is
  forced to Light Tracing, and `_Pulse`, `_PulseElapsed`, `_PulseWindow` and `_PulseAtCamera` reach the kernels. Light
  paths start at time 0 and add every segment's length times the group index (`Paths/TimeOfFlight.hlsl`). Each camera
  connection keeps only the lanes whose time falls inside the window. Only light tracing is timed, so MIS never mixes
  timed and untimed strategies.
- MIS (cp-59). Strategy MIS weights every contribution by the balance heuristic over the strategies that could have
  made the same path. These are a camera path hitting a lamp, NEE, and a light vertex (or lamp point) joining the
  camera. Each path carries two running ratios per lane in `GpuPathState.MisVcm` and `MisVc`. They follow the recursion
  of Georgiev's "Implementing Vertex Connection and Merging", restricted to these three strategies. `StartCameraMis`
  and `StartLightMis` set them up, `MisHit` updates them at every hit, and `MisBounce` updates them after every bounce
  (a delta bounce zeroes the join at that vertex). `LampHitWeight`, `NextEventWeight`, `CameraConnectionWeight` and
  `LampConnectionWeight` in `Paths/Mis.hlsl` turn them into weights. The camera's pdf is counted over the whole image,
  $1/(A\cos^3\theta)$, since $N$ light paths compete with $N$ camera paths. NEE's pdf of a lamp point is its real one
  (the cone for spheres, `NextEventPdfArea`), and a light path draws its lamp point again at its first hit to get it.
  Light paths stop at Max Bounces so both sides reach the same paths. Suppression stays for Path Tracing, so its
  images are unchanged. The devlog `Docs/Checkpoints/cp-59-mis-weights.md` has the math.
- Bidirectional joins (cp-60). In Strategy MIS, the Join kernel runs after each Intersect and before Shade. It joins
  every camera vertex to each of its slot's stored light vertices (112 B, now with the light path's lanes and MIS
  numbers stored after the hit), up to the total length the other strategies reach, $d_c + d_l \le$ Max Bounces $- 1$.
  A join adds $\beta_c f_y G f_x \beta_l$ with $G = |\cos_y||\cos_x|/d^2$, weighted by `JoinWeight` and scaled by
  $|C|/|C \cap L|$ on the lanes both paths still carry. With every join traced, the recursion adds $V_{cm}$ at every
  bounce, so MIS mode is full BDPT. The devlog `Docs/Checkpoints/cp-60-bdpt-connections.md` has the math.
- Strategy views (cp-61). Every place light is added knows its strategy $(s, t)$. Here $s$ counts vertices from the
  light side (the lamp point counts) and $t$ counts vertices from the camera side (the pinhole counts). A lamp hit or
  the sky at camera depth $d$ is $(0, d+2)$, NEE there is $(1, d+2)$, a join to light depth $d_l$ is $(d_l+1, d+2)$, a
  light vertex splatted to the camera is $(d_l+1, 1)$ and a lamp point is $(1, 1)$. `ViewedWeight` passes only the
  strategy chosen by Show One Strategy (`_ViewLightVertices`, `_ViewCameraVertices`, 0 for all), with its MIS weight or
  with 1 (`_ViewWeighted`). The weighted views of every strategy add up to the MIS image (MirrorBox, 20 views, to
  $2\times10^{-9}$).
- Beams (cp-54). A `BeamEmitter` (with its `Emitter`, whose strength is irradiance $E$) is a light with no object. It
  uses `LightShape.Beam`, its aperture is the unit square, and it emits only along local $+z$. Camera paths can't find
  it by bouncing, so NEE handles it exactly. `SampleBeam` follows the point back along the beam to the aperture and
  returns pdf 1 inside and 0 outside, giving $fE\cos\theta/P$. Light paths leave from a uniform aperture point along
  the beam with $\beta_0 = EA/P$, and the beam's own vertex never connects to the camera. Every light reads its
  emission through `GpuLight.MaterialIndex`.
- Display transform (cp-55). After exposure, Display can bring out-of-gamut colors in at equal luminance
  (`DesaturateIntoGamut` mixes toward gray $(Y, Y, Y)$ by $t = c/(c - Y)$, where $c$ is the lowest channel) and tone map
  with AgX (log2 between $-12.47$ and $4.03$, a polynomial sigmoid, then back to linear for the sRGB blit). Both are
  display settings, off by default, and AOVs skip them. On BacklitPrism the clamp showed out-of-gamut pixels 25% too
  bright at the median, and gamut mapping holds them within 0.5%.
- Metal limits (cp-53). Metal allows 8 writable buffers per kernel, but ShadeLight silently dropped writes at 7, so
  kernels stay at 6 writable buffers or fewer. Structs with `float3` fields must be read from read-only buffers. A
  kernel that traces a ray and splats from it drops its writes, hence two connect kernels. All three fail silently.
- Time budget. A wave is the smallest unit of work, because its buffers only live for one frame's graph.
  `WaveScheduler` keeps a cursor into the current sample and runs as many waves as fit in Frame Budget (ms). It judges
  by the smoothed milliseconds per wave and grows at most twofold per frame. Each path carries its own sample index, so
  one frame can finish one sample and start the next. Budget 0 runs exactly one sample per frame.
- Stats. Args adds each bounce's survivor count to a small buffer that is read back asynchronously. The inspector's
  counts arrive a few frames late and never stall the GPU.
- Tools. Tools never touch the settings asset, since asset edits made in Play Mode stay after it ends. They set
  `PathTracerOverrides` (the full list is in `Tools/README.md`), ask `DisplayCapture` for the next displayed frame, or
  ask `AccumulationCapture` for each pixel's mean radiance as floats. Movie mode and the furnace check in `Tools/` are
  built on these.
- Spectrum. A path carries a `SampledSpectrum`, four lanes in a `float4`. In RGB mode the lanes are (r, g, b, 0). In
  spectral mode they are wavelengths and all four are live: a hero wavelength and three rotated a quarter of the
  wavelength CDF from it (cp-34), or lane 0 alone while the wavelength is locked. Generate draws its `SampledWavelengths`
  once and later kernels only read them, and the lane bits in its flags mark which lanes still carry light. Resolve
  divides by their average so terminated lanes are made up for. Generate, GenerateLight, Shade, ShadeLight, Join and
  Resolve compile an RGB and a `SPECTRAL` variant (`multi_compile_local`), and each pass sets the keyword both ways on
  its own command buffer. In spectral mode Shade evaluates every material, light and the sky at the path's four
  wavelengths, Resolve accumulates XYZ, and Display converts the average to sRGB. `Runtime/Spectra/README.md` diagrams
  the whole color pipeline.
- Split screen. Every wave runs twice on the same random numbers, once per color mode, into two accumulation buffers.
  `FrameContext.InMode` tells each pass which keyword to set. Display shows RGB left of the divider and spectral right
  of it, so the divider can move across converged images without restarting anything, and each half matches its
  single-mode render pixel for pixel. The second buffer only exists while split screen is on. Split Axis (cp-57a) runs
  the divider across the image instead. `_SplitScreen` is 0 off, 1 vertical, 2 horizontal, and Display compares rows
  instead of columns.
- Wavelength lock. Lock Wavelength (or `PathTracerOverrides.LockedWavelength`) makes every spectral path trace one
  wavelength. A fixed wavelength is no integral to estimate, so Resolve accumulates the radiance itself, and Display
  tints it with that wavelength's hue (`WavelengthTint`). The lock only touches the spectral image, so in split screen
  the RGB side is unaffected.
- Frame constants. Values that hold for the whole frame travel in one constant buffer, `FrameConstants`, uploaded once
  and read through `GpuData.hlsl`. Only per-dispatch values stay as separate uniforms: `_Depth`, the queue offsets,
  `_RayCount`, `_Resolution`, `_CameraWeight` (Resolve), `_LightWeight` (Fold), and `_GamutMapping` and `_ToneMapping`
  (Display).

The checkpoint devlogs in `Docs/Checkpoints` explain why each piece is built this way.
