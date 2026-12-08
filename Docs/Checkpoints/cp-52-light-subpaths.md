# cp-52-light-subpaths

Goal. The other half of every sample. Each camera slot gets a partner path that starts on a lamp, bounces through the
scene with the same four wavelengths, and stores its vertices for later connection. Nothing reaches the image yet
(cp-53 connects light vertices to the camera), so every image stays byte-identical, and a light furnace checks the light
paths through the power they carry.

Scene `Furnaces/LightFurnace.unity`: a 2 m sphere seen from inside, with a 10 cm lamp sphere 0.5 m above its center.
Every surface reflects 50%, and the lamp gives off exactly 1 W.

## What changed

1. **Starting a light path** (round 1).
   - `DrawWavelengths` (`SampledWavelengths.hlsl`) is the wavelength draw both Generate kernels share.
   - `SampleLightStream` and `STREAM_LIGHT` (`Sampler.hlsl`) give light paths their own random numbers.
   - `LightAreaPoint`, `LightEmission` and `SampleLightEmission` are in `Lights.hlsl`.
   - `StartFullQueue` (`Queues.hlsl`) is Generate's "every slot starts alive" block, now shared.
   - `Wavefront/GenerateLight.compute` is the new kernel.
2. **Continuing it** (round 2).
   - `GpuLightVertex` (80 B) and `LightVertexFlags` (`FrontFace`, `Delta`).
   - `_MaxLightVertices` at constant offset 252, where `_Padding4` was.
   - `StoreLightVertex` (`Paths/LightVertices.hlsl`).
   - An `importance` flag on `SampleBsdf` and `SampleGlass` that drops refraction's $\eta^2$.
   - `SurvivesRouletteFrom` (`RussianRoulette.hlsl`).
   - `BounceRay` (`Trace.hlsl`), shared by Shade and ShadeLight.
   - `Wavefront/ShadeLight.compute` is the new kernel. GenerateLight keeps $\beta_0$ in the light path's `Radiance`.
3. **The light phase** (round 3).
   - Settings `LightPaths` (off) and `MaxLightVertices` (6), both in `RenderParams`.
   - `PathBuffers.Create` is Generate's buffer creation, now shared.
   - New types: `LightVertexBuffers`, `GenerateLightStage`, `ShadeLightStage` and `RecordLightPhase`, which runs before every wave's Generate.
   - A second splat buffer and fold for split screen's spectral image.
4. **The check.**
   - `LightPathStats`, `LightStatsBuffers` and `LightPathTotals` sum each depth's throughput with cp-51's `Splat`, and `SLOT_SPLAT_ROUNDING = 7`.
   - `LightTable.TotalPower` gives the lamps' total power.
   - The `Light Furnace Check` menu runs it, using the scene and the `LightFurnaceWall` and `LightFurnaceLamp` materials.

## The math

### Leaving a lamp

A light path picks a lamp (probability $P$), a uniform point on it (pdf $1/A$) and a cosine-weighted direction (pdf
$\cos\theta/\pi$). Its throughput is what it carries over the probability of having made those choices:

$$\beta_0 = \frac{L_e \cos\theta}{P \cdot \frac1A \cdot \frac{\cos\theta}{\pi}} = \frac{L_e\,\pi A}{P} = \frac{\Phi}{P}.$$

The cosines cancel, so every path leaving a lamp carries the same amount. Averaged over picks,
$E[\beta_0] = \sum_\ell P_\ell \Phi_\ell / P_\ell = \sum_\ell \Phi_\ell$, the scene's total power. Picking by power gives
$P_\ell = \Phi_\ell / \Phi$, so every path carries exactly $\Phi$ whichever lamp it left, and the pick adds no noise.

### Shared wavelengths

A connection multiplies the light side's throughput by the camera side's in each lane, so both halves must hold the same
wavelengths. The draw is a pure function of the pixel and the sample index (the hash has no state), so GenerateLight
calls the same `DrawWavelengths` as Generate and gets the same four, with nothing passed between the kernels. All its
other decisions draw from stream 1, the top 8 bits of the dimension, so a light path never reuses the camera's numbers.
Otherwise the lamp a light path leaves would always be the one the camera's NEE aims at.

### Radiance and importance

Entering glass squeezes a beam's solid angle by $n^2$, so radiance rises by $n^2$ while power stays the same. A camera
path estimates radiance, so it applies cp-43's $\eta^2$ factor at every refraction. A light path carries power, and only
Fresnel's split touches it, which the branch choice already cancels. pbrt calls the two conventions Radiance and
Importance transport. The camera's factor would cancel for a prism (in and out), but not inside glass, where BDPT's
connections and Ch8's fog will look.

### Roulette for light paths

`SurvivesRoulette` survives with probability equal to the largest lane, which assumes a path starts at 1. A light path
starts at $\beta_0 = \Phi/P$, so it rolls on $\beta / \max(\beta_0)$ instead, the fraction of its lamp's light it still
carries. Otherwise a 300 W lamp's paths would never roulette, and a 1 mW lamp's would die at once, with survivors
boosted 1000 times.

### The light furnace

Light leaving the lamp crosses vacuum, so the first wall receives all of $\Phi$. Every surface keeps half, so averaged
over all light paths (ended ones counted as 0), vertex $k$ receives

$$E[\beta_k] = \Phi \cdot 0.5^{\,k-1}.$$

The power absorbed over all bounces adds up to $\Phi(\frac12 + \frac14 + \dots) = \Phi$, exactly once. Roulette doesn't
change this average. It only spreads it over fewer, brighter paths. The lamp's radiance is $L_e = 1/(4\pi^2 r^2) = 2.533$
for $r = 0.1$ m, so $\Phi = \pi \cdot 4\pi r^2 \cdot L_e = 1$ W.

### Storage

$2^{18}$ slots $\times$ 6 vertices $\times$ 80 B is 120 MiB per wave, as transient render graph buffers. Each slot owns
a fixed run of vertices (`slot * _MaxLightVertices + depth - 1`), so no two threads write the same one and no
atomics are needed.

## Decisions

**[Learn] A light path's starting throughput?** $L_e\pi A/P$. The answer given was $L_e$, which is radiance, power per area
per steradian. A path stands for a share of everything the lamp emits, so with $\beta_0 = L_e$ doubling the lamp's size
would leave every caustic as bright as before. $L_e A$ drops the cosine's integral $\pi$ and the pick, so two equal lamps
would come out half as bright. $L_e\cos\theta/P$ leaves out the point and direction pdfs, so sideways paths would carry
almost nothing and the cosine would count twice.

**[Learn] Why share the camera path's wavelengths?** Connections multiply lane by lane. Right. Saving a draw is a side
effect, not the reason. The wavelength CDF is a scene buffer any kernel can read. Lamps emit continuous spectra, and the
four wavelengths are the pixel's sample of them.

**[Decide] How do light paths fit into the wavefront?** A light phase per wave (recommended). Slot $i$ pairs with slot
$i$, Intersect, the queues and Args are reused, and the light paths finish before their camera partners start. The cost
is roughly double the tracing per sample. Alternating frames would keep partners a frame apart across restarts. One
kernel per light path would bring back the divergence cp-07 removed.

**[Decide] What is stored from each light path?** Every vertex up to a cap of 6 (recommended), 120 MiB. Storing nothing
until BDPT would mean reworking both kernels later. Full depth (16) would be 320 MiB for vertices deep paths rarely
reach.

**[Learn] A light path refracting into glass?** Leave its throughput unchanged. The answer given was to divide by
$\eta^2$. That multiplies by 2.25 entering and 0.444 leaving, which cancels for a prism by luck but puts 2.25 times the
power inside the glass. Multiplying by $\eta^2$ applies the radiance conversion to power. $\eta$ alone is wrong too,
since a beam narrows in both directions.

**[Learn] Why no emission or NEE on a light path?** Light paths carry light, they don't gather it. Right. Light found by a
light path would be on a lamp-to-lamp path no camera sees. A light path hitting a lamp's front just scatters off it.
Double counting with NEE is the camera's problem, not this one, and it isn't a speed trade.

**[Learn] What should a light path's roulette compare?** Its throughput over its starting throughput. Right. Raw
throughput makes the lamp's power decide how often its paths die. A cap alone wastes work on near-dead paths. A fixed
50% kills bright and dim paths alike.

**[Decide] The vertex layout?** Plain floats, 80 B (recommended). Packing to 64 B saves 24 MiB but adds encode and
decode code, and `half` overflows at 65,504, which a boosted caustic can pass. Storing only the position and the
throughput would grow back by BDPT.

**[Decide] When does the light phase run?** Behind a Light Paths setting, off by default (recommended). Every image and
its speed stay as before until cp-53 turns it on. Always-on would charge every frame for unused paths, and a check-only
path would drift from the real scheduling.

**[Decide] Light paths in split screen?** Both images, with a splat buffer each (recommended). The prism demo needs
RGB light tracing's white caustic beside spectral's rainbow. Spectral-only would show no caustic on the RGB side, and
shared paths can't work, since lanes mean different things in each mode.

**[Learn] Lamps of 1, 2 and 5 W picked by power, the mean $\beta_0$?** 8 W, the total. The answer given was 5 W, the
lamp picked most often, but a path from it carries $5/(5/8) = 8$ W, and so does every other path. $8/3$ forgets the
$1/P$, and dividing by a pdf doesn't normalize to 1.

**[Learn] The 3rd vertex in the 50% light furnace?** $\Phi/4$. The answer given was $\Phi$. "Nothing escapes" rules out
openings, not absorption, and $\Phi$ at every vertex would mean the walls absorb infinitely more than the lamp emits.
$\Phi/8$ counts leaving the lamp as a bounce, and $\Phi/2$ assumes roulette's boost restores absorbed light.

**Decisions made without asking, recorded for the video:**

- **The pace.** The checkpoint started Dec 8, three days before the deadline. Pure light tracing (skipping vertex
  storage, MIS and BDPT) was offered as the faster route to the prism demo. The learner chose to keep the plan,
  dedicating the three days to it.
- **The light stream.** Light paths draw from stream 1 (`STREAM_LIGHT << DIMENSION_STREAM_SHIFT`), which cp-12 reserved.
  At depth 0 they reuse the camera's slot numbers, the light pick and point in `SLOT_LIGHT_*` and the direction in
  `SLOT_BSDF_*`, and the first hit is depth 1.
- **$\beta_0$ lives in `Radiance`.** Light paths gather nothing, so the field is free. `KeepHeroOnly` zeroes the same
  lanes of it as of `Throughput`, so the roulette ratio stays lane-consistent, and its scale is a scalar (`MaxValue`),
  so zeroed lanes never divide 0 by 0.
- **The vertex holds the light arriving**, after absorbing glass and before the BSDF. cp-53 multiplies it by the BSDF
  toward the camera, not toward the next bounce.
- **`ObjectIndex` instead of a material index**, since it gives the material and the light id, and it's what
  `GpuHit` already holds.
- **Delta vertices are stored, flagged.** BDPT's MIS counts every vertex, and cp-53 skips the flagged ones.
- **A per-slot vertex count**, reset by GenerateLight, so a slot never reads a stale vertex from an earlier wave.
- **`BounceRay` sits in `Trace.hlsl`, not `Rays.hlsl`**, as first shown. It takes a `SurfaceHit`, which Trace defines,
  and Rays including Trace would have been a circular include.
- **`PathBuffers.Create`**: Generate's buffer creation moved into it so both Generate kernels share it, with the
  learner's comments on the counter and args counts and on DX12's raw buffers moved verbatim.
- **The light phase is skipped when a scene has no lamps**, since every slot starts alive and would have nowhere to
  start.
- **ShadeLight can't be culled** (`AllowPassCulling(false)`), since nothing reads its vertices until cp-53, and the render
  graph drops passes whose outputs go unread.
- **Light paths have their own stats.** Args writes their per-depth counts into `LightPathStats`, not the camera's live
  path counts, so the inspector's numbers don't mix the two.
- **The check measures through `Splat`**, cp-51's buffer's first real use. Each depth's throughput is added as fixed
  point and read back every frame. The lamp is 1 W, so a frame's sums stay far below a uint's range.
- **A sphere inside a sphere**, not a box of quads, so the furnace is closed by construction with no seams.
- **RGB checks the absolute power, spectral only the ratios.** A spectral lane carries its own wavelength's emission
  before the $1/p(\lambda)$ that Resolve and the splat apply, so its mean starting throughput (1.0175 here) isn't the
  lamp's power.
- **Readbacks in flight at a restart** can add one frame of the previous run to the totals. Over millions of paths
  that's far below the 1% tolerance.

## Problems hit

- **The scratchpad was wiped** over the week away, along with the render helpers and the cp-48 baselines. The helpers
  were rebuilt from the session record. New baselines came from the committed cp-51 code: stash the shader changes,
  refresh, reimport, render. The first try skipped the refresh, so its "before" images may have used the new code, and
  it was redone.
- **URP stuck on "Blitter is already initialized"** after regenerating the HLSL headers, which also rewrites URP's own.
  None of our code threw. One `Blitter.Cleanup()` fixed it.
- **Null material references in the furnace scene.** The build script created the materials and assigned them in one
  go, and the references saved as null (the cp-41 gotcha). The first check found no lights and so no light paths.
  Reassigning them by path fixed it.

## Verification

| Check | Result |
|---|---|
| Compile, 12 kernel files | 0 errors, no shader messages |
| Rounds 1 and 2, Cornell spectral and RGB, ColorChecker at 16 samples | byte-identical to cp-51 |
| Light furnace, RGB, 17.1 M light paths | mean start over lamp power 1.00000; vertices 1 to 6 within 0.204% of $0.5^{k-1}$ |
| Light furnace, spectral | vertices 1 to 6 within 0.176% |
| Cornell and ColorChecker, Light Paths off | byte-identical to cp-51 |
| The same with Light Paths on | byte-identical to cp-51 |
| Split screen with Light Paths on | renders |
| Console | empty |

Vertices 1 and 2 come out exact (1.00000 and 0.50000). Every light path in a closed sphere hits a wall, and nothing
roulettes before vertex 2. From vertex 3 on, roulette's noise appears and grows as fewer paths survive, centered on the
expected values. The images being identical with Light Paths on shows the light phase leaves the camera's random
numbers and buffers alone.

The light phase's cost isn't measured yet. Timing through the CLI's per-frame captures came out at about 6 s per 64
samples with and without it, which is dominated by the captures. cp-53 will measure it from the stats.

## Shots to capture

- [ ] The light furnace's console, vertex by vertex halving.
- [ ] The light furnace from inside: a glowing lamp and dim walls, lit only by camera paths for now.

## Explainers to build (Manim)

- A lamp sending out a cosine-shaped spray of paths, each tagged with the same $\Phi/P$.
- A beam entering glass, its cone of directions narrowing by $n^2$, radiance rising while the power stays the same.
- A bar of power halving at every wall of the light furnace, the absorbed halves stacking up to exactly $\Phi$.
