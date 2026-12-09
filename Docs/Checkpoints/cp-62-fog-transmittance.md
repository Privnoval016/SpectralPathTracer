# cp-62-fog-transmittance

Goal. The first step of Ch8: homogeneous fog that dims every segment crossing it. Fog only absorbs here. Scattering, which
makes a beam glow in haze, is cp-63.

## What changed

1. **`FogVolume`**: a component that fills a unit cube or a sphere of diameter 1, placed and scaled by its transform, with
   extinction $\sigma_t$ per meter.
2. **`GpuVolume`** (80 B: WorldToLocal, Shape, Extinction) and **`VolumeShape`** (Box, Sphere). `TracedRegistry.Volumes`,
   `VolumeTable` and `SceneChanges` carry them to the GPU as `_Volumes` and `_VolumeCount`.
3. **`Media.hlsl`**: `BoxInterval`, `SphereInterval`, `VolumeInterval` and `Transmittance`.
4. **Transmittance on every segment of every strategy**:

   | Segment | Where |
   |---|---|
   | Camera bounces, and the sky | Shade |
   | NEE shadow rays | `SampleDirectLight` |
   | Light-path bounces | ShadeLight, before the vertex is stored |
   | Light tracing's connections and lamp splats | `ConnectToCamera` |
   | Joins, and the camera's segment into $y$ | Join |

5. **`Scenes/Furnaces/FogBeamFloor.unity`**: BeamFloor with a fog slab, an exact check.

## The math

### Beer-Lambert

Extinction $\sigma_t$ is a rate: over a step $dx$, light loses the fraction $\sigma_t\,dx$:

$$\frac{dL}{dx} = -\sigma_t L \quad\Rightarrow\quad T(d) = e^{-\sigma_t d} .$$

Crossing several volumes, the optical depths add: $T = e^{-\sum_i \sigma_i d_i}$. At $\sigma_t = 0.5$ per meter, 2 m keeps
$e^{-1} = 0.368$.

### Volumes as intervals

Each segment is intersected with every volume analytically. In the volume's own space (its `WorldToLocal`), an affine map
keeps the line's parameter $t$, so the distances found there are world distances:

- **Box:** the slab test on $[-0.5, 0.5]^3$: $t$ at each pair of faces, entry the largest near $t$, exit the smallest far $t$.
- **Sphere:** $|o + t d|^2 = 0.25$, a quadratic in $t$.

The interval is clipped to the segment, $[\max(t_0, 0), \min(t_1, d)]$. A segment starting inside the fog gets
$t_0 < 0$, clipped to 0.

### MIS is unchanged

No strategy samples anything by the fog in cp-62. $T$ multiplies the light a path carries, $f$, not any pdf, so every MIS
weight stays as it was.

## Free or built?
- **Fog dimming a beam** needs fog volumes, so it is tier 4. We built the volume, the intervals and the transmittance on every segment.
- **Exact Beer-Lambert falloff** is tier 3 once the extinction is a material number. Here $\sigma$ is gray, so no color effect appears yet.

## Decisions

**[Learn] Light crossing 2 m of fog at $\sigma_t = 0.5$ per meter keeps?** $e^{-1} \approx 0.37$. The answer given was 0.25.
- *Why $e^{-1}$:* removal is continuous, a fixed fraction of what's left in every tiny step.
- *0.25* treats 0.5 as a per-meter survival probability, which would mean $\sigma_t = \ln 2 \approx 0.69$. A rate of 0.5
  keeps $e^{-0.5} = 0.61$ per meter, and $0.61^2 = 0.37$.
- *0* is the linear first term of $e^{-x}$, only valid for thin fog.
- *0.5* is no physical law.

**[Decide] How does a fog volume's boundary work?** Overlap intervals (recommended, chosen).
- Volumes live in their own table and are never hit. Each segment sums the distance it spends inside each one.
- No bounce depth is spent on crossing a boundary, there's no medium to track, and shadow rays and joins use the same
  function.
- cp-63 samples scattering distances within the same intervals.
- *Interface surfaces* (the roadmap's original plan) would spend a bounce per crossing and make shadow rays step through
  invisible surfaces.

**[Learn] Which segments need transmittance?** Every segment of every strategy (right). Each strategy is unbiased on its own,
so if one skipped the fog it would disagree with the others. The checks below compare all three.

**[Learn] With absorbing fog, do the MIS weights change?** No, $T$ is part of $f$ (right). Nothing is sampled by the fog until
cp-63's free flight, whose distance pdf then joins the path's pdf.

**Note during the round.** When building is finished, the learner wants an interactive learning module (exam-mastery) to go
through every part of the renderer before the presentation.

**Decisions made without asking, recorded for the video:**

- **Box and sphere only.** Both are exact and cheap, and they cover slabs, rooms of haze and spherical fog.
- **The sky's segment runs to `ESCAPE_DISTANCE` (1e30)**, past every bounded volume.
- **The camera ray's own segment through the fog** is applied in Shade before any branch, so the sky, emission and every
  later contribution see it. The Join kernel runs before Shade, so it applies the same factor to its local copy.
- **`ConnectToCamera` applies it once** for both the lamp splats and the light vertices.
- **`MediumIn`, `MediumOut` and `MediumId` stay reserved.** The interval design doesn't need them.
- **The exact checks** use a slab spanning the whole scene, so every beam and camera ray crosses all of it, and a sphere
  centered on the camera, which every camera ray leaves after exactly its radius.

## Problems hit

None. Every check passed on the first run, and ShadeLight's extra code stayed within the Metal limit (the light furnace
passes).

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console | clean |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| MirrorBox BDPT | byte-identical to cp-60 |
| Light furnace | passes, the same numbers as before |

FogBeamFloor: a 0.4 m slab, $\sigma_t = 1$, from $y = -0.6$ to $-0.2$ across the whole scene, 256 samples. Each of the
11,151 footprint pixels must read $0.13783\, e^{-0.4/\cos 30^\circ}\, e^{-0.4/|d_y|}$, from 0.1567 to 0.1623 across the
footprint:

| Strategy | Measured over expected | Per pixel |
|---|---|---|
| Path tracing | 1.0000 | 0.990 to 1.002 |
| Light tracing | 1.0000 | 0.964 to 1.035 (splat noise) |
| BDPT | 1.0000 | 0.964 to 1.035 |

A fog sphere of radius 0.5 centered on the camera, which the beam never enters, 128 samples. Every pixel must read
$0.13783\, e^{-0.5}$: path tracing, light tracing and BDPT all gave 1.0000.

## Shots to capture

None. Absorbing fog only dims the image, and the fog shots come with scattering in cp-63.

## Explainers to build (Manim)

- Beer-Lambert: a beam of particles crossing a slab, each thin layer removing the same fraction, the curve $e^{-\sigma_t x}$
  drawn underneath.
- A ray crossing two overlapping volumes, its entry and exit points marked, the optical depths adding.
