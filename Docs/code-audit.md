# Code audit (2026-12-09)

Four read-only reviewers covered the whole codebase after Ch11:
- Runtime/Rendering and the kernels;
- Runtime/Scene and Spectra;
- Shaders/Include;
- Tools, Editor, Tests and every README.

Nothing was changed by the audit itself. The fixes came after it.

**Applied the same day:**
- **Tiers A, B and C in full.**
- **Tier D:** only the ShadeLight split. `Paths/Bounce.hlsl` now holds `SampleOnward` and `AbsorbInGlass`, shared by Shade and ShadeLight. The other tier D refactors are deferred.
- **Tier E:** the author's comments were kept.
- **A comment pass:** 159 inline comments were loosened to the author's scratch-note voice.

**Checks:**
- A script stripped comments from both versions and compared the code, and only comment text had changed.
- Twelve scenes were byte-identical before and after every step: the three baselines, MirrorBox, PrismBeam, FogCornell, SlowMotionLight, GlassDragon, SoapBubble, CompactDisc, LightSources and MilkyTank. Findings are grouped by what fixing them costs. "Pixels" means a fix could change a rendered
image. Every item below is "no" unless marked.

**Overall.** The top-level split is sound:
- the renderer, stages and kernels;
- components, then the scene compiler, then GPU tables;
- per-type behavior on the type, with material and shape branches centralized in `Bsdf.hlsl` and `SceneData.hlsl`;
- one include per idea in most of `Shaders/Include`.

There are no struct ternaries (a Metal hazard), and every kernel is within the UAV budget. The problems cluster in a few
places: stale docs, a few dead members, one overloaded include (`Media.hlsl`), duplicated bounce logic between the two shade
kernels, and repeated boilerplate in tables and tools.

## Tier A: documentation that is wrong today (no code risk)

| Where | Problem |
|---|---|
| `Tools/README.md` | Says every demo has a disabled Path Inspector, but `DiamondVsGlass` has none. |
| `Runtime/Scene/README.md` (fog section) | Names `Attenuation` and `PathAbsorption`, which don't exist (`Transmittance`, `OpticalDepths`, `SamplePathScatter`, `PathFlightWeight`). |
| `Runtime/Scene/README.md` | Says `MediumId`, `MediumIn` and `MediumOut` stay reserved "until media arrive". Media arrived, and `MediumId` now holds the glass for time of flight. |
| `Runtime/Scene/README.md` | The SceneChanges row omits beams and fog volumes. The "decode sRGB" row says `SceneCompiler` (it's `MaterialTable`, `EmissionResolver`, `SceneSky`). |
| `Runtime/Rendering/README.md` | Says the light vertex is 80 B (it's 112 B). Says only Generate, Shade and Resolve have SPECTRAL variants (six kernels do). Says "8 UAVs" while ShadeLight broke at 7. |
| `Tools/README.md`, `Runtime/Rendering/README.md` | The override list misses Spectral, LockedWavelength, Strategy, StrategyView, SplitPosition and the probe pixel. `Splat Check` is not listed. |
| `Textures/ColorCheckerPhoto.png` | No source or license anywhere. |
| `Meshes/README.md` | Says `CompactDisc.asset` was generated in the Editor, but no generator is in the repo. |
| `Runtime/Rendering/Frame/PinholeCamera.cs` | Refers to `PathTracer.compute`, which no longer exists. |
| `Stages/DisplayStage.cs`, `Display.compute` | Summaries say "exposure and a clamp" and miss gamut, AgX, split and overlays. |
| `Stages/ShadeLightStage.cs` | Comment "nothing reads the vertices until cp-53" is stale. |
| `Sampling/Sampler.hlsl` | Says each bounce uses 2 dimensions (it reserves 16). |
| `SceneData.hlsl:22-24` | Two comments merged onto one line, and `_WavelengthCdf` has none. |
| `Spectrum/LineSpectrum.hlsl`, `Spectrum/RgbSpectrum.hlsl` | The header describes another file's job, and a comment points at its own file. |
| `MeshBvh.cs` (`MaxLeafSize`) | The comment says the median split is used. It's the best bin, and the median only when centroids coincide. |
| `TracedSphere.cs`, `TracedPlane.cs` | The quadric's doc comment sits on `Uv` instead of `LocalQuadric`. |
| `TracedRegistry.Version`, `Lights.hlsl`, `Mis.hlsl` headers | Describe less than the code does now (asset edits, light-path starts, joins and strategy views). |

## Tier B: dead code and one real bug (low risk, no pixels)

- **Bug:** `MetalSurface.Pack` logs its missing-n,k warning on every rebuild, which is every frame while anything animates. It
  should warn once.
- **Unused fields and properties:**
  - `ShaderIDs.OutputID`;
  - `WaveScheduler.WavesPerFrame`;
  - `PathBuffers.WaveStart` and its constructor argument;
  - `IntersectStage.Record`'s unused `frame` parameter;
  - `GpuObject.MediumIn` and `MediumOut`, which are written as -1 and never read. Removing them changes the struct layout, and
    the generated HLSL must be regenerated.
- **Unused functions:** `SphereQuadric` (Quadric.hlsl) and `UniformHemispherePdf` (Sampling.hlsl).
- **Smaller items:**
  - a no-op line in `SamplePathScatter`;
  - `QuadNormal`'s unused `position` parameter;
  - an unused `using System;` in `FurnaceCheck.cs`;
  - an unused include in `Aov.hlsl`.

## Tier C: moves for explainability (mechanical, no pixels)

- **Split `Media.hlsl`**, which does six jobs. `InGlass` and `CrossSurface` go to `Paths/PathState.hlsl`, `PickLane` next to
  `LaneMask`, and Henyey-Greenstein to a small phase include. `Media.hlsl` then reads as one idea, fog along a segment, and
  TimeOfFlight stops including fog for a flag test.
- **Keep material knowledge in `Bsdf.hlsl`.** Add a shared `GlassIndices` used by both `SampleGlass` and `GroupIndex`, move
  `GrooveAcross` next to the grating, and add a `LaneWavelengths` helper for the three copies of the RGB-or-spectral wavelength
  block.
- **One far-distance constant** instead of `ESCAPE_DISTANCE`, `TRACE_REACH` and `CONVEX_FAR`, which are all 1e30.
- **Declare the spectrum buffers in the spectrum includes**, so `Spectrum/` stops pulling in the whole scene through
  `SceneData.hlsl`.
- **`BuildConstants`** moves out of `PathTracerRenderer` into `FrameConstants.From`.
- **File moves:**
  - `Upsampling.cs` split from `RgbSpectrum`;
  - `PathInspectorRepaint` and the FollowSceneView overlay into `Editor/`;
  - `EmitterState` and `SkyColors` into `Components/`, `SpectralMaterial` into `Surfaces/`;
  - `AccumulationProgress` into `Stats/`.
- **Renames:**
  - the two different `UniformShare` constants;
  - `LightPathTotals.ScenePower` and `MaxVertices`;
  - `_StoredLightVertices`.

## Tier D: bigger refactors (after the presentation, or with pixel diffs)

- **Split the ShadeLight kernel and share the bounce block.** The kernel is 120 lines and 6 levels deep, so it's the hardest
  to explain live. Split it like Shade's `ScatterOnward`, and share the bounce block (phase or BSDF sample, MIS bounce,
  hero-only, glass absorption) between Shade and ShadeLight. Pixels: possibly (float order). Needs before and after diffs.
- **Move `SumLightVertices`** out of ShadeLight.compute into its own file. That needs a new shader-asset field.
- **Give the three capture tools a shared `CaptureSequence` base.** ContactSheet, StrategyGrid and MovieMode copy the same
  state machine.
- **Give the six scene tables one base**, with list plus `GrowableBuffer`. Make `GrowableBuffer` handle empty tables, and drop
  the misleading "one record" comments.
- **Write the CPU spectrum lookups once.** There are three copies of the table lookup and line sum, and three copies of the
  5 nm resample loop.
- **Split `MeshBvh.Partition`** into bin, sweep and partition. The node count must stay 132,983.
- **Split `Bsdf.hlsl`** (557 lines) into Fresnel, ThinFilm and Grating includes, and give `Mis.hlsl` a smaller include graph.

## Tier E: your own informal comments (your call)

The reviewers flagged comments that read as scratch notes. They're yours, so they change only if you want:
- "(goat)", "wtf binary search", "and yay", "hoo ray" (SigmoidTable.cs);
- "funny matrix transformation" (Cie.cs);
- "funny hash function thats pretty good apparently" (Hash.hlsl);
- "pdf from stat511 holy crap" and "orthonormal basis orthonormal basis" (Sampling.hlsl);
- "gyro! its the golden spin! STEEL BALL RUN" (Sampler.hlsl);
- "float4 math is so fire" (SigmoidSpectrum.hlsl);
- "this is like the same thing as the C# mirror" (SampledWavelengths.hlsl).

## Notes (style, optional)

- Doc blocks are missing on several public tool and table types: one-line `//` instead of `/** <summary> */`.
- Some constants sit inside "Private Fields" regions.
- A few braces on single-statement ifs (Resolve, Display, Sky).
- Double blank lines are used unevenly.
- The capture tools and checks have no shared helper for PNG writing and PASS/FAIL logs.
- No gizmos for boxes, convex shapes, meshes or fog volumes.
- No README for `Editor/` or `Tests/`.
- `Assets/InputSystem_Actions.inputactions` looks unused.
