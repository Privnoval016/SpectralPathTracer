# Editor

Editor-only code: inspectors, gizmos, overlays and the spectrum generators. It is its own assembly, so nothing here ships.
The check and capture tools live in `Tools/` (see `Tools/README.md`).

| Folder | Files | What it does |
|---|---|---|
| `Accumulation` | `AccumulationRepaint`, `GameViews` | Repaints the Game view in Edit Mode while samples are still accumulating, so the image converges without Play Mode. |
| `Accumulation` | `PathInspectorRepaint` | Redraws the Scene view when the path inspector reads back new paths, since gizmos only update on a repaint. |
| `Gizmos` | `TracedShapeGizmos` | Wireframes of each traced shape in the Scene view, tinted by its material's albedo. |
| `Gizmos` | `BeamGizmos` | A `BeamEmitter`'s aperture and a few of its parallel rays. |
| `Inspectors` | `PathTracerSettingsEditor` | The settings asset's Inspector, with a live sample count under the usual fields. |
| `Inspectors` | `SpectralMaterialEditor`, `EmitterEditor` | Material and emitter Inspectors, with a spectrum preview drawn by the same code the renderer uses. |
| `Inspectors` | `MeasuredSpectrumEditor`, `LineSpectrumEditor` | Plots of measured and line spectra. |
| `Inspectors` | `MetamerRecipeEditor` | The Build Metamers button on a `MetamerRecipe` asset. |
| `Inspectors` | `SpectrumPreview` | The shared drawing helper for the spectrum plots. |
| `Inspectors` | `SubclassPickerDrawer` | The dropdown for `[SubclassPicker]` fields, such as a material's `Surface`. |
| `Overlays` | `FollowSceneViewOverlay`, `FollowSceneViewSettings` | The "Follow Scene View" overlay, which makes the Main Camera copy the Scene view in Edit Mode. |
| `Overlays` | `RayFanOverlay`, `RayFanSettings` | The "Ray Fan" overlay, a grid of the path tracer's camera rays from the main camera. |
| `Spectra` | `CieShaderTables` | Tools > Spectral Path Tracer > Generate CIE Shader Table. |
| `Spectra` | `SmitsShaderTables` | Tools > Spectral Path Tracer > Generate Smits Shader Table. |
| `Spectra` | `MeasuredSpectrumImporter` | Tools > Spectral Path Tracer > Import Spectra From CSV. |
| `Spectra` | `SigmoidTableBuilder`, `SigmoidFit`, `Cielab` | Tools > Spectral Path Tracer > Build Sigmoid Table, the fit it runs, and the CIELAB distance the fit is judged by. |
| `Spectra` | `Metamers`, `MetamerRecipe` | Builds a metamer of a reflectance under a lamp. The recipe is a ScriptableObject (Create > Spectral Path Tracer > Metamer Recipe). |

`Runtime/Spectra/README.md` explains what the spectrum generators produce.
