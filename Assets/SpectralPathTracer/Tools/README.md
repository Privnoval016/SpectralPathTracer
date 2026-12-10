# Tools

These are debugging and filming tools. They live in their own assemblies, so the core runtime never depends on the Input
System or on any tool. They reach the renderer only through static hooks in the runtime. `AccumulationProgress` reports
how far accumulation has got. `PathTracerOverrides` overrides settings or asks for a restart. `DisplayCapture` reads back
a displayed frame, `AccumulationCapture` reads back each pixel's mean radiance, and `PathProbe` records one pixel's paths
and spectrum.

`PathTracerOverrides` holds these, each nullable and cleared by `Clear()`:

| Override | Sets |
|---|---|
| `TargetSamples` | the sample count accumulation stops at |
| `FrameBudgetMs` | the frame budget, in ms |
| `SplitPosition` | where the split screen divider sits |
| `LockedWavelength` | the locked wavelength in nm |
| `Spectral` | the color mode (a tool forcing one mode also turns split screen off) |
| `Strategy` | the light transport strategy |
| `StrategyView` | the one $(s, t)$ strategy shown |
| `StrategyViewWeighted` | whether that view carries its MIS weight |

`RequestRestart()` asks accumulation to start over. The probe pixel is not an override. `PathProbe.Pixel` holds it.

- `FlyCamera` flies the camera in Play Mode (WASD, Q and E, look while Space or the right mouse button is held).
- The "Follow Scene View" overlay makes the Main Camera copy the Scene view in Edit Mode.
- `MovieMode` renders a Timeline frame by frame, each to a fixed sample count, and saves PNGs.
- `ContactSheet` renders the scene locked at 400, 420, ..., 700 nm in Play Mode, each tile to the same sample count, and
  tiles them into one labeled 4 by 4 image at `Recordings/ContactSheets/<scene>.png`. Add it to any GameObject while in
  Play Mode. It disables itself when done and clears its overrides.
- `StrategyGrid` (cp-61) renders each BDPT strategy $(s, t)$ alone in Play Mode, up to Max Segments. It tiles them with
  one row per path length and $s$ counting up across it, at `Recordings/StrategyGrids/<scene>-weighted.png` (or
  `-unweighted`). It forces Strategy MIS while it runs. Weighted tiles are each strategy's MIS share and add up to the
  image, so raise Exposure first for slides. Unweighted tiles show what each strategy finds alone. ContactSheet and
  StrategyGrid share `TileSheet`, which shrinks captures into tiles and stamps the pixel-font labels.
- `TemperatureSweep` drives an `Emitter`'s temperature from a 0 to 1 Progress that a Timeline animates. It steps evenly
  in mireds ($10^6/T$), so equal steps look like equal color changes. `Scenes/Showcases/Color/BlackbodySweep.unity` films
  it with movie mode from 1800 to 10,000 K.
- `LightSwitcher` steps an `Emitter` through a list of lamps (a color, a blackbody, a measured spectrum or lines each)
  at the emitter's own luminance. Press L in Play Mode for the next one, with its name in the corner, or animate its
  Index in a Timeline. `Scenes/Showcases/Color/ColorChecker.unity` switches between nine lamps, from D65 to F11 and
  sodium.
- `SplitDivider` drags the split screen divider in Play Mode. Press the left button within a few pixels of the line and
  drag, sideways for a vertical divider and up or down for a horizontal one (Split Axis, cp-57a). It maps the cursor
  through the same letterbox as Present (`PresentStage.FitInside`), so the line stays under it. It sets
  `PathTracerOverrides.SplitPosition`, which clears when the component is disabled or Play Mode ends.
- `SplitWipe` films a wipe from RGB to spectral. Split screen accumulates both whole images every frame and the divider
  only picks which one each pixel shows. The scene converges once to Samples, and then only the divider moves, one saved
  frame each, as a hold, an eased crossing and a hold. From 1 shows only RGB and To 0 only spectral. Swap them to wipe
  back. Turn Split Screen on and add it in Play Mode with the settings asset, and the frames land in
  `Recordings/<scene>Wipe/`. It clears its overrides and disables itself when done.
- `RenderQueue` (an asset, `Settings/RenderQueues/`) lists shots. Each shot has a scene, a `PathTracerSettings` preset
  from `Settings/Presets/`, a kind (Still, Movie or Wipe), a sample count and a timeout. Press Run in its Inspector and
  `RenderQueueRunner` renders them one after another, unattended:
  1. It copies the job's preset over the live settings, opens the scene and enters Play Mode.
  2. A still converges to Samples and saves `Recordings/Presentation/<Name>.png`. A movie turns on the scene's `Movie Mode`
     object at Samples per frame. A wipe adds a `SplitWipe`, and the preset must have Split Screen on.
  3. Movies and wipes become `Recordings/Presentation/<Name>.mp4` through ffmpeg (Homebrew's), in the background.
  4. It leaves Play Mode and moves to the next job.

  It skips jobs whose output already exists, so Run again after a Stop picks up where it left off. Delete a file to
  render it again. It keeps the Mac awake with `caffeinate` while it runs, logs to `Recordings/RenderQueue.log`, and puts
  the live settings back at the end or on Stop. Entering Play Mode reloads scripts, so its state lives in
  `SessionState`.
- `PathInspector` draws the last 16 paths behind one render pixel in the Scene view. Bounces take the hero wavelength's
  hue, counted lights are yellow, lights skipped by suppression are orange, and shadow rays are yellow when they reach
  the light and red when blocked. In the Game view it puts a crosshair and a panel with the newest path's four
  wavelengths and the pixel's spectrum, each 5 nm bin $\sum L/p$ over $N$ times 5 nm. Type the pixel or press P in Play
  Mode over the pixel. Most scenes have a disabled "Path Inspector" object (`DiamondVsGlass` has none). While it's off
  the renderer records nothing.
- Tools > Spectral Path Tracer > Furnace Check reads the accumulated radiance back as floats and judges it against
  the scene's `FurnaceExpectation`.
- Tools > Spectral Path Tracer > Light Furnace Check judges the light paths' throughput per depth (cp-52), see below.
- Tools > Spectral Path Tracer > Noise Check > Save Reference stores the accumulated image of the open scene, ideally
  at a few thousand samples, in `Recordings/NoiseReferences/<scene>.bin`. Compare reports the current image's RMSE and
  relative MSE against it, in linear sRGB. Turn split screen off first.
- Tools > Spectral Path Tracer > Splat Check (`SplatCheck`) runs the `SplatTest` kernel, a million threads adding to four
  pixels. Whole steps must sum exactly, fractional ones must land within 5 sigma of their expected sum, and two runs
  must give identical sums (cp-51).
- Tools > Spectral Path Tracer > Spectrum Check proves the CIE tables, the XYZ to sRGB matrix and the $1/p$ of
  wavelength sampling against known values.
- The other Tools menu items (Generate CIE Shader Table, Generate Smits Shader Table, Import Spectra From CSV and Build
  Sigmoid Table) are documented in `Runtime/Spectra/README.md`.

## Movie mode

1. Animate the scene with a Timeline on a PlayableDirector, with Play On Awake off. Keyframes recorded in the Timeline
   window work as they are. A clip built by hand that moves the Animator's own transform is root motion and does
   nothing, so bind such a clip to a parent of the camera instead.
2. Add `MovieMode` (disabled) and set its Director, Frame Rate, Samples Per Frame and Frame Budget (ms). Turn off
   `FlyCamera` so it doesn't fight the Timeline.
3. Enter Play Mode and enable `MovieMode`. Frames go to `Recordings/<timeline name>/frame_0000.png` at the project root
   (ignored by git), and the component disables itself after the last one. Unity can be in the background.
4. Make a video with `ffmpeg -framerate 30 -i frame_%04d.png -c:v libx264 -pix_fmt yuv420p -crf 12 movie.mp4`.

Between frames the scene compiler notices transforms, the camera and every `Emitter`'s values. Other animated
component fields don't fire `OnValidate`, so the scene isn't rebuilt for them, and ScriptableObject fields can't be
keyframed. A Timeline's automatic length can land a hair short (5.999999999999 s), which drops the last frame, so give
it a fixed length.

```mermaid
sequenceDiagram
    participant M as MovieMode (Update)
    participant O as PathTracerOverrides
    participant R as PathTracerRenderer (render)
    participant C as DisplayCapture
    participant G as GPU

    M->>O: target N, budget, restart
    Note over M: StepTo(frame): Director.time = frame / fps, Evaluate
    loop until a fresh report says N samples
        R->>G: waves of the current movie frame
        R-->>M: AccumulationProgress (Reports, Samples)
    end
    M->>C: Request(OnCaptured)
    R->>G: Display, then a readback of the display texture
    G-->>C: pixels, 1 to 3 frames later
    C-->>M: sRGB pixels
    Note over M: write frame_NNNN.png, then StepTo(next)
```

`MovieMode` steps only from the capture callback. A step in the same `Update` as the request would restart accumulation
in the very frame the readback copies, and the file would hold the next frame's first samples.

## Furnace check

The furnaces are scenes with an answer known from the math, in `Scenes/Furnaces/`. Open one with the Game view
visible, let it render, and run Tools > Spectral Path Tracer > Furnace Check. It logs PASS, or an error on FAIL, with
the mean, min and max radiance and the sample counts. Run both after every checkpoint that touches light transport.

| Scene | Setup | Expected | Judged on |
|---|---|---|---|
| `Furnace` | albedo 1 sphere in a uniform sky of 1 | exactly 1 | every pixel, tolerance $10^{-4}$ |
| `FurnacePlanes` | two facing planes, emission 1, linear albedo 0.5, black sky | $2 - 2^{-16} = 1.99998$ at 16 bounces | the mean, tolerance $2 \times 10^{-3}$ |
| `FurnaceMirror` | a mirror sphere in the same sky of 1 | exactly 1 | every pixel, tolerance $10^{-4}$ |
| `FurnaceGlass` | a glass sphere in the same sky | 1 | the mean, tolerance $10^{-3}$ |
| `FurnaceDispersive` | a dispersive glass sphere in the same sky, which must stay flat and colorless | 1 | the mean, tolerance $10^{-3}$ |

`BeamFloor` (cp-54) has no expectation component. A collimated beam of irradiance 1 at 30 degrees on a 50% floor must
light its footprint at $\frac{0.5}{\pi}\cos 30^\circ = 0.13783$, both path traced (NEE alone finds a beam) and light
traced. At cp-54 both gave 0.13783 over the footprint's 10,375 interior pixels at 512 samples.

`FogBeamFloor` (cp-62) adds a 0.4 m fog slab of $\sigma_t = 1$ between the beam and the floor. Each footprint pixel must
read $0.13783\, e^{-0.4/\cos 30^\circ} e^{-0.4/|d_y|}$, the beam's crossing times the camera ray's, with $d_y$ that
pixel's ray direction. At cp-62 path tracing, light tracing and BDPT all gave 1.0000 of it over 11,151 pixels at 256
samples.

`FogFurnace` (cp-63) is the white furnace sky seen through a fog sphere that only scatters (albedo 1, $g = 0.5$, optical
radius 2). Energy is conserved, so every pixel must read 1, and it did in path tracing and BDPT at 64 bounces. This only
checks energy conservation, since fog that scatters nothing reads 1 too. `FogCornell` checks scattering itself. Path
tracing, light tracing and BDPT must agree on the fogged box.

### Light furnace

`Furnaces/LightFurnace.unity` checks light paths, which never reach the image before cp-53. It is a 2 m sphere seen
from inside with a 10 cm lamp sphere, every surface at linear albedo 0.5 and the lamp at exactly 1 W. Turn on Light
Paths (Strategy Sum), let it render, and run Tools > Spectral Path Tracer > Light Furnace Check. GenerateLight adds the
starting throughput and SumLightVertices adds every stored vertex's throughput, both into fixed point sums
(`LightPathTotals`), so the check also proves each run's end marker. It expects:

| Measured | Expected | Mode |
|---|---|---|
| mean starting throughput over the lamps' power | 1 | RGB only, since a spectral lane is its wavelength's emission before $1/p(\lambda)$ |
| mean throughput reaching vertex $k$, over the start | $0.5^{k-1}$ | both, tolerance 1% |

At cp-52 RGB gave 1.00000 and every vertex came within 0.21% over 17.1 million light paths. Vertices 1 and 2 are exact,
since nothing roulettes before vertex 2.

With the wavelength locked, the check expects white light's radiance at that wavelength, $D65(\lambda_0)$ times
`CIE_D65_SCALE`, and judges every pixel again, since nothing about the color is random.

In spectral mode each sample carries one wavelength, so single pixels are noisy. The check then judges only the mean,
against each expectation's spectral tolerance (0.01).

In RGB mode the sphere has no noise at all (every sample is exactly 1), so a single sample is enough and any deviation
is a bug. The check can't see where samples go, only what they weigh, and its paths never reach Russian roulette. The
planes cover multiple bounces and roulette. Picker colors are sRGB and get converted to linear, so a linear albedo of
0.5 is 0.735357 in the picker.

## Spectrum check

Each line logs PASS, or an error on FAIL. It needs no scene.

| Check | Expected | Catches |
|---|---|---|
| Sum of $\bar y$ at 1 nm | 106.857 | a wrong or shifted table |
| Flat light's chromaticity $x$, $y$ | $1/3$, $1/3$ | unequal curve areas |
| D65 at $Y = 1$ through the matrix | sRGB (1, 1, 1) | a wrong or transposed matrix |
| Flat $Y$ from 65,536 uniform wavelengths, over the $\bar y$ integral | 1, within 0.02 | a missing $1/p$ (it would read about 0.002) |
| Sigmoid fits of gray, the Cornell walls and the sRGB primaries | delta E under 0.1, and the color rebuilt from the nm coefficients | a broken fit or coefficient conversion |
| 1,000 random colors through the sigmoid table | worst delta E under 1 | a broken table or lookup |
| A 6504 K blackbody at $Y = 1$ | sRGB (1.043, 0.984, 1.036), within $2 \times 10^{-3}$ | a wrong Planck constant or normalization |
| Planck's peak at 1800 K, scanned | Wien's $2.898 \times 10^6 / 1800 = 1610$ nm, within 1 nm | a wrong exponent or unit |
| Flat $Y$ through the eye's wavelength pdf, evenly spaced $u$ | exactly 1, within $10^{-3}$ | a CDF, search or pdf that disagree |
| $Y$ of a blackbody resampled on the 5 nm grid at 1800, 6504, 10,000 K | 1, within $2 \times 10^{-3}$ | a broken luminance scale or resample |
| Sodium's color at $Y = 1$ | (2.772, 0.587, -0.128), the matching functions at its line centers 2 to 1 | a broken line integral or normalization |
| Sodium's line areas | exactly 1 | a wrong peak for a given width |
| Sodium's $Y$ through a table built from its own lines, evenly spaced $u$ | 1, within $10^{-3}$ | `erf` weights, the 0.02 nm search or the pdf disagreeing |

It also notes, without judging, how far the measured Cornell walls are from the hand-picked Cornell colors.

## Noise check

RMSE is ruled by bright pixels. Relative MSE, $\frac{(x - r)^2}{r^2 + 0.01}$ per pixel, weighs every pixel by its own
brightness, so report both. Compare setups at the same sample count against one reference. The reference's own noise
adds about $N_{\text{test}}/N_{\text{ref}}$ to the measured variance, 3% at 64 against 2048. The table from cp-30 is in
its devlog.
