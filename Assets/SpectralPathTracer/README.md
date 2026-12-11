# Spectral Path Tracer folders

Everything the renderer needs lives in this folder. The table lists each top-level folder and what it holds. Folders with their own README link to it for detail.

| Folder | What it holds |
|---|---|
| [`Runtime/`](Runtime) | The renderer's C# code, in the `SpectralPathTracer` assembly. Three parts, each with a README. |
| [`Runtime/Rendering/`](Runtime/Rendering/README.md) | The URP render feature and the wavefront pipeline. `Stages/` holds one class per compute kernel, `Frame/` the per-frame buffers and the wave scheduler, `Accumulation/` the image and splat buffers, `Settings/` the settings assets and their enums, `Capture/` and `Stats/` the screenshots, path probe and counters. |
| [`Runtime/Scene/`](Runtime/Scene/README.md) | How a Unity scene becomes GPU data. `Components/` holds what you add to GameObjects (shapes, emitters, beams, fog, sky), `Surfaces/` the material and BSDF types, `Compilation/` the tables built from them (materials, lights, meshes and BVH, wavelengths), `GpuData/` the structs shared with HLSL. |
| [`Runtime/Spectra/`](Runtime/Spectra/README.md) | Spectral math on the CPU: the CIE tables, blackbodies, measured and line spectra, RGB-to-spectrum upsampling and the wavelength distribution. |
| `Shaders/` | The GPU code. `Wavefront/` holds one `.compute` file per kernel (Generate, Intersect, Shade, Shadow, Resolve, the light-path kernels, Join, Connect, Splat, Display). `Include/` holds the shared HLSL, split into `Shapes/`, `Materials/`, `Paths/`, `Sampling/` and `Spectrum/`, plus the lights, fog, sky and camera files. |
| [`Editor/`](Editor/README.md) | Editor-only code: custom inspectors, gizmos, Scene view overlays, the spectrum importer and the metamer builder. |
| [`Tools/`](Tools/README.md) | Tools for using and checking the renderer. `Runtime/` has the fly camera, movie mode, split wipe, light switcher and path inspector. `Editor/` has the render queue, the furnace and noise checks and the mesh generators. |
| [`Tests/`](Tests/README.md) | Edit Mode tests for the sampler, the warps, camera rays, the display transform and individual kernels. |
| [`Scenes/`](Scenes/README.md) | Every scene. `Demos/` holds the presentation demos, `Showcases/` the effects grouped by topic (classics, color, fog, glass, lights, waves), `Furnaces/` the energy-conservation checks. |
| `Materials/` | `SpectralMaterial` assets, one folder per scene or topic (Cornell box, gems, glass, metals, waves, still life and more). |
| [`Data/Spectra/`](Data/Spectra/README.md) | Measured spectra as CSV files and the assets imported from them, with the source and license of each. |
| [`Meshes/`](Meshes/README.md) | Triangle meshes for `TracedMesh`, with their sources and credits. |
| [`Textures/`](Textures/README.md) | Albedo textures and the studio HDRIs used as skies, with their sources. |
| `Settings/` | The live `PathTracerSettings`, the URP renderer asset, the shader references, `Presets/` for each scene's look and `RenderQueues/` for overnight renders. |
| `Prefabs/` | The Cornell box prefab. |

## Assemblies

| Assembly | Folder | Depends on |
|---|---|---|
| `SpectralPathTracer` | `Runtime/` | URP and the Core render pipeline |
| `SpectralPathTracer.Editor` | `Editor/` | the runtime |
| `SpectralPathTracer.Tools` | `Tools/Runtime/` | the runtime and the Input System |
| `SpectralPathTracer.Tools.Editor` | `Tools/Editor/` | the runtime, tools and editor assemblies |
| `SpectralPathTracer.Tests` | `Tests/EditMode/` | the runtime and the Test Runner |
