# cp-53-connect-to-camera

Goal. Light paths reach the image. Every diffuse light vertex, and the lamp point each light path starts from, joins the
pinhole camera. It finds the pixel it projects to, tests that nothing blocks the line to the pinhole, and splats its light into
cp-51's buffer. A Light Tracing mode makes the image from light paths alone, and it reproduces path tracing: the Cornell box to
4 decimals, and MirrorBox's walls and glass caustic wherever light tracing can see.

## What changed

1. **The camera's side** (round 1).
   - `ProjectToCamera` and `CameraImportance` are in `Camera.hlsl`.
   - `ConnectToCamera` and `CameraConnection` are in a new `Paths/CameraConnection.hlsl`.
2. **Connections** (round 2).
   - `SampleColor` (`SampledSpectrum.hlsl`) is Resolve's lane-to-color conversion, now shared, and Resolve calls it.
   - `GpuSplatRay` (48 B, with a depth stamp) and `BuildSplatRay`.
   - ShadeLight connects every non-delta vertex, and GenerateLight connects the lamp vertex with weight $\beta_0/\pi$.
   - `Wavefront/Connect.compute` has two kernels, `TestVisibility` and `SplatVisible`, recorded by `ConnectStage` after GenerateLight and after every ShadeLight.
   - `WaveImages` carries each image's sums and splats, so split screen's light paths splat into their own image.
3. **Light Tracing** (round 3). A setting that turns on Light Paths and skips the camera's bounce loop, so Generate and Resolve
   only count the sample.

## The math

### The pinhole's importance

A pixel's value is the radiance averaged over it. With the measurement's own cosine,

$$I = \int W_e(\omega)\,L(\omega)\cos\theta\,d\omega .$$

The image plane sits at $z = 1$ with area $A = 4\,\text{aspect}\tan^2\frac{\text{fov}}{2}$. A patch $dA$ at angle $\theta$ is
$1/\cos\theta$ from the pinhole and tilted by $\theta$, so it covers $d\omega = \cos^3\theta\,dA$. Averaging over the area needs
$W_e\cos\theta\cos^3\theta = 1/A$, so

$$W_e = \frac{1}{A\cos^4\theta}.$$

At the scenes' 39.3 degree vertical field of view and 16:9, the image corner sits about 36 degrees off the axis, where
$1/\cos^4\theta \approx 2.3$.

### The connection

A light vertex holds $\beta$, the light arriving at it. Joining it to the pinhole adds the BSDF toward the camera, the geometry
term and the importance:

$$C = \beta\, f(\omega_i \to \omega_c)\, \frac{|\cos\theta_v| \cos\theta_c}{d^2}\, W_e(\theta_c) .$$

The lamp vertex has no incoming direction. Its weight is $L_e$ over the pick and point pdfs, $L_e A/P = \beta_0/\pi$: a Lambertian
emitter acts like a surface with "BSDF" $1/\pi$, which is the $\pi$ that cosine direction sampling divided out.

### Why no $1/N$

A pixel's own importance uses its area $A/N_{pix}$, so it is $N_{pix}$ times larger than the whole-image $W_e$. One sample traces
$N_{pix}$ light paths, and averaging over them divides by $N_{pix}$, which cancels exactly. This holds because every sample traces
exactly one light path per pixel.

### Lane share per connection

Each connection is a complete estimate, splatted when it's made. It divides by the lanes alive at that moment, as Resolve does
for a whole camera path. Connections before dispersive glass use all four lanes, and connections after it use the hero alone,
times 4. Scaling every connection by the path's final share would make walls lit before the glass 4 times too bright.

### What light tracing can't see

- **Delta surfaces seen directly.** Glass and mirrors send light in one direction, which hits a point camera with probability 0, so they're black in a light-traced image.
- **The sky.** Light paths start only at lamps in the light table, so the sky's light is missing everywhere, seen directly or bounced.

Both Cornell box scenes have black skies, and the check masks out delta pixels.

### Matching path lengths

A camera path with Max Bounces $B$ finds light through at most $B$ surfaces. A light path connects from vertex $k \le$ Max Light
Vertices. The two estimate the same paths when the limits are equal, so the check uses 4 and 4.

## Free or built?
- **Light tracing** is tier 4. It adds no physics. Paths that start at the lamp make caustics findable, and on diffuse surfaces it reproduces path tracing to 4 decimals.
- **MirrorBox's floor caustic** is tier 1 as geometry. Light tracing makes it clean, but it cannot show glass or mirror surfaces themselves, which stay black.

## Decisions

**[Learn] How does $W_e$ depend on $\theta$?** $1/\cos^4\theta$. The answer given was $1/\cos\theta$, the tilt alone, which would
leave the corners about 1.9 times too dark. A constant $W_e$ would vignette by $\cos^3\theta$, and $\cos^4\theta$ is a real
camera's vignetting, the inverse of $W_e$.

**[Learn] Which product is a light vertex's splat?** $\beta f|\cos\theta_v|\cos\theta_c W_e/d^2$. The answer given was
$\beta W_e\cos\theta_c/d^2$, which leaves out the BSDF and the vertex's cosine. $\beta$ is stored before the BSDF, so without
$f$ a black wall would splat like a white one. $\beta f|\cos\theta_v|/d^2$ has no camera half. $\beta f W_e$ ignores distance,
so a wall 4 m away would come out 16 times too bright against one 1 m away.

**[Learn] Pure light tracing looking at the prism?** Black. Right. Light through glass would have to leave from a delta vertex,
which can't connect to a point camera. Walls seen through glass need the camera ray to refract, the caustic lands on the
screen and not on the glass, and nothing seen through glass connects.

**[Decide] Should the lamp vertex connect?** Yes, from GenerateLight (recommended). The light-traced image is complete, with the
lamps included, so the comparison runs over the whole image. Connecting only stored vertices would leave the lamps black.
Connecting only in light tracing mode would put a mode branch where MIS will weight both.

**[Learn] Why no $1/518{,}400$?** The per-pixel importance is $N_{pix}$ times larger. The answer given was that the fold divides by
the sample count. The fold divides by nothing, and Display's `w` counts samples, not light paths. Splat size is no reason,
and Resolve never sees splats.

**[Learn] Hero lane alone after dispersive glass: how is the splat scaled?** $\times 4$ at this connection only. The answer given
was $\times 4$ for every connection of the path. That makes earlier four-lane connections 4 times too bright, and they're already
splatted when the share changes. No scaling leaves dispersed caustics 4 times too dark, and dividing by 4 makes them 16 times
too dark.

**[Decide] How does a connection carry its pixel?** A splat ray type (recommended), over reusing the shadow ray's probe field
or splatting without a visibility test. The type stayed, and Metal changed how it travels, as described below.

**[Learn] Why must Resolve run in light tracing?** It counts the sample in `w`. The answer given was that Resolve folds the splats,
which is the Fold pass's job, while Resolve never touches the splat buffer. Lamps are found by the light paths themselves, and
the Fold also empties the splats.

**[Learn] PrismScreen's sky in light tracing?** All of it is missing. The answer given was that only the sky seen directly is
missing. A light path carries only its own lamp's light and never gathers, so the sky's light on surfaces is missing too.

**[Decide] How is a light-tracing-only image made?** Camera paths count samples only (recommended). Full camera paths with the
light dropped would waste all the camera tracing, and a separate image would need a second sample count.

**[Decide] Which scene checks glass?** MirrorBox with the delta pixels masked (recommended), over a purpose-built caustic box or
Cornell only.

**Decisions made without asking, recorded for the video:**

- **Field of view corrected.** The round 1 explanation first quoted 60 degrees. The scenes use 39.3 degrees, which gives the
  corrected numbers above.
- **`ProjectToCamera` assumes an unscaled camera.** It inverts the camera's rotation by transposing it, which is only right when
  the camera object has no scale. No scene scales it, so this is noted rather than handled.
- **The pixel comes from flooring the projected position**, the same box filter Generate's jitter integrates over.
- **Splat rounding draws from its own hash** of slot, sample and depth, separate from the sampler's stratified dimensions.
- **Three Metal problems reshaped round 2**, all silent, with no console or compiler message:
  1. ShadeLight with the shadow queue needed 9 writable buffers, and Metal allows 8.
  2. A struct with `float3` fields read from a writable buffer comes back empty. Connect saw `MaxDistance = 0` everywhere and
     never splatted.
  3. A kernel that runs `Occluded` on a ray and then splats from that ray writes nothing, though each half works alone.

  So connections don't queue. Every slot holds one splat ray, stamped with the depth that made it. `TestVisibility` marks each
  slot whose ray from this depth reaches the pinhole, and `SplatVisible` splats the marked ones, reading the rays read-only.
  GenerateLight writes every slot at the start of each wave, so no ray from an earlier wave is ever taken. Each was found by
  dispatching kernels on small test buffers from an eval and reading them back.
- **Light tracing mode skips the bounce loop, not Generate.** The paths still start, so `w`, the sample index and the
  wavelength draw stay exactly as in path tracing.
- **The glass mask comes from the light-traced image itself**: pixels with no splat after 1,024 samples. That covers both balls
  and the black sky around the box.

## Problems hit

- **Light paths added nothing.** The first comparison with light paths on was exactly 1.0000. Probes narrowed it down in steps.
  GenerateLight connected 100% of lamps, Fold ran, and the Connect pass was recorded and executed, yet a constant splat inside
  Connect never landed. Dispatching Connect by hand on test buffers, adding and removing pieces, isolated the two Metal problems
  above. Along the way some probes passed for the wrong reason: the compiler removed a ray read that nothing used, so nothing
  was being tested.
- **9 writable buffers in ShadeLight.** Metal's limit is 8. The console error showed only after a render.
- **URP broken by a cleanup run on a healthy Blitter.** After regenerating headers, `Blitter.Cleanup()` was run without checking
  that its error was present, and URP lost its blit materials. Re-initializing the Blitter fixed it. Since then, the console is
  checked first.
- **The path tracer stopped drawing.** A recompile rebuilt the URP feature between adding the `Connect` shader field and
  assigning it, so the feature found the shaders asset incomplete and left no pass (Unity's default sky showed). Calling
  `PathTracerFeature.Create()` rebuilt it.
- **A race in the image-dump helper.** It compared a file still being written. It now waits.

## Verification

Light tracing against path tracing, Max Bounces and Max Light Vertices both 4:

| Check | Result |
|---|---|
| Light tracing mode is real | camera live paths 0 at every depth; 4.1 M light paths per 8 samples |
| Cornell spectral, 1,024 samples, light traced over path traced | 1.0000 overall; 48 blocks 0.9987 to 1.0011 |
| Cornell RGB, 512 samples | 1.0000, 0.9996, 0.9999; blocks 0.9985 to 1.0016 |
| MirrorBox spectral, 1,024 samples, delta and sky pixels masked (53.6%) | 0.9988; the 11 fully visible blocks 0.9969 to 1.0026 |
| MirrorBox's floor caustic | 0.9967 over 16 by 8 px at its core, 0.9874 over 32 by 16 px with the falloff |
| Cornell spectral, light paths on over off (two estimates added) | 2.02 at 256 samples |
| Light Paths off, Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| Light furnace, RGB | passes, worst vertex 0.184% |
| Console | empty |

**Cost**, GPU time per frame from `FrameTimingManager`, one full sample per frame at 960 by 540:

| Mode | GPU per sample |
|---|---|
| Path tracing | 22.6 ms |
| Path tracing plus light paths, 6 vertices | 54.0 ms |
| Light tracing alone, 4 vertices | 41.5 ms |

The light phase costs more than path tracing. Most of it is the two connect kernels running over all 262,144 slots at every
depth, the price of the Metal workarounds. A compacted queue of connecting slots would cut it, and it goes on the Deferred list.

## Shots to capture

- [ ] The light-traced Cornell box beside the path-traced one: the same image from opposite directions.
- [ ] The light-traced MirrorBox: black balls, a clean caustic. Then the path-traced one with its speckled caustic.
- [ ] Light Paths on with path tracing: the image twice as bright, two estimates added (until MIS).

## Explainers to build (Manim)

- Equal pixels on a flat image plane covering less solid angle toward the edges, and $W_e$ undoing it.
- A light vertex projecting onto the image along the line to the pinhole, the geometry term drawn on it.
- A glass ball between a lamp and the camera: light paths through it light the floor, and none can reach the pinhole from the glass.
