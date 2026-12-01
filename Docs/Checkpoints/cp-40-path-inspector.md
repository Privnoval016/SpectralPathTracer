# cp-40-path-inspector

Goal. See what the renderer actually does for one pixel. The path inspector draws the last 16 paths behind a pixel in
the Scene view, with every bounce and every shadow ray, and a panel in the Game view shows the newest path's four
wavelengths and the spectrum the pixel has gathered so far. It is the recurring HUD for the rest of the video.

Use. Every demo scene (CornellBox, ManyLights, SphereLamp, ColorChecker, SodiumBox) has a disabled "Path Inspector"
object. Enable it, then type a render pixel in its inspector, or press P in Play Mode to probe the pixel under the
cursor. Disabled, nothing is recorded and nothing is read back.

## What changed

1. **Probe pixel.** `FrameConstants._ProbePixel` (offset 248, the old `_Padding3`) holds the probed pixel's index, or
   `0xFFFFFFFF` for none. A kernel thread whose `path.PixelIndex` matches writes a record.
2. **Records** (`Shaders/Include/Paths/Probe.hlsl`):
   - Generate's `StartProbe` writes a `GpuProbePath` (camera origin, wavelengths, sample) into slot `SampleIndex % 16`
     and clears that slot's 17 `GpuProbeVertex` records.
   - Shade's `ProbeVertex` records each hit as a bounce, a counted light, a light skipped by suppression, or an escape,
     with the throughput on arrival. `ProbeShadowRay` records where its shadow ray aims.
   - The Shadow kernel learns which record to update from `GpuShadowRay.ProbeVertex` (the record index plus 1, in
     the old `Padding` slot) and marks it reached or blocked.
   - Resolve's `FinishProbe` stores the final radiance and adds the spectrum.
3. **Readback.** `ProbeRecorder` owns the buffers, clears them when the probed pixel changes, and reads them back
   asynchronously only while a pixel is probed. `PathProbe` is the static hook the tool reads, like
   `AccumulationCapture`.
4. **Tool.** `PathInspector` (Tools/Runtime) draws the paths with gizmos and the crosshair and panel with `OnGUI`,
   scaled from a 1080-pixel layout. `PathInspectorRepaint` (Tools/Editor) repaints the Scene view when new paths
   arrive. `Cie.WavelengthTint` is the C# twin of the shader's label color.

## The math

### The pixel's spectrum

The panel estimates the pixel's radiance per nm averaged over each 5 nm bin,

$$\bar L_b = \frac{1}{\Delta\lambda}\int_{b} L(\lambda)\,d\lambda .$$

Each of a sample's four lanes draws a wavelength $\lambda_i$ with pdf $p(\lambda_i)$, so $L_i / p(\lambda_i)$ counted
only when $\lambda_i$ falls in the bin is an unbiased estimate of the integral. Averaging the lanes and the samples,

$$\bar L_b \approx \frac{1}{N\,\Delta\lambda} \sum_{n=1}^{N} \sum_{i=1}^{4} \frac{1}{4}\,\frac{L_{n,i}}{p(\lambda_{n,i})}\,\mathbf{1}[\lambda_{n,i} \in b] .$$

The bins hold the running sums, the last slot holds $N$, and the panel divides. It is the same $1/p$ that turns
the spectral estimate into XYZ, kept per bin instead of collapsed onto three curves.

Two things show up on screen. A bin only fills when a path both lands a wavelength in it and finds light, so a dark
pixel's plot is sparse at first. And wavelengths the distribution rarely draws, like the deep red tail, arrive with a
large $1/p$, so their bars are spiky until many samples have landed there.

## Decisions

**[Decide] How does the inspector get a pixel's path?** Recorded on the GPU. The paths drawn are the ones the renderer
traced, by construction, and nothing about the physics is copied to C#. The cost is one compare per thread in four
kernels and a few small buffers. Replaying on the CPU would need C# twins of the sampler, the BSDFs, light selection,
cone sampling and the spectral lanes, and any mismatch would show a path the GPU never took.

**[Decide] Which paths are drawn?** The last 16 samples, newest opaque and older ones faint. It shows the spread of
bounce directions and how often shadow rays reach a light, at $16 \times 17$ vertex records. Only the latest path
flickers and hides the variety, and every path so far becomes a hairball and grows without bound.

**[Learn] What does spectrum bin $b$ show?** $\sum \tfrac14 L_i / p(\lambda_i)$ over the lanes in the bin, divided by
$N$ times 5 nm. Right. Without the $1/p$, a bin's height would also count how often wavelengths are drawn there, so
under sodium the doublet's bin would be inflated by the distribution itself. Multiplying by $p$ would square that.
Turning the pixel's XYZ back into a spectrum can't work, since infinitely many spectra share one XYZ (cp-36).

**[Decide] Where does it show?** The 3D path in the Scene view and a crosshair and panel in the Game view. The Scene
view can orbit around the path, and the panel sits where the presentation happens. Drawing the path over the Game view
would collapse paths into the screen into short strokes, and the Scene view alone would leave the panel out of the
presentation.

**[Decide] Where does the component live?** Disabled in each demo scene, wired to the settings. It is ready to tick on
live and costs nothing while off. Adding it by hand each time would take a moment on stage, and a dedicated scene would
miss the scenes whose lights are worth inspecting.

**Why P to pick a pixel?** The left button drags the split screen divider and the right button turns the fly camera,
so a key under the cursor avoids both.

**Why does the shadow ray carry its record index?** The Shadow kernel has no frame constants or depth, and the shadow
ray already had a spare 4 bytes. Storing the index plus 1 lets 0 mean "not probed", so the kernel needs nothing else.

**Why clear on a new pixel instead of restarting the render?** The probe never changes the image, so restarting would
throw away samples for nothing. Clearing the records lets the panel start over while the image keeps accumulating.

## Verification

| Check | Result |
|---|---|
| Kernels | compile with no messages |
| Cornell spectral and RGB at 16 samples, probe off and on | byte-identical to cp-39 |
| Split screen at 16 samples, probe off against on | byte-identical |
| The saved scenes with the disabled inspector | byte-identical to cp-39 |
| Both furnaces | unchanged |
| Records on a back wall pixel | shadow rays fan to the lamp, some blocked by the tall block; escapes leave through the open front |

## Problems hit and fixes

- The panel drew tiny on a high resolution Game view, since `OnGUI` works in screen pixels. It is laid out for a
  1080-pixel screen and scaled by `GUI.matrix`.

## Shots to capture

- [ ] The Scene view orbiting a pixel's 16 paths, shadow rays fanning to the lamp.
- [ ] The panel's spectrum filling in as samples arrive, on a pixel under sodium (one bar) and under D65 (smooth).
- [ ] An orange vertex on the lamp, the light suppression skipped because the shadow ray before it counted it.

## Explainers to build (Manim)

- A histogram of $L/p$ samples converging on a smooth spectrum as $N$ grows.
