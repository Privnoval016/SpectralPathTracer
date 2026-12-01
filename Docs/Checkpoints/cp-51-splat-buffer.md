# cp-51-splat-buffer

Goal. Ch7 starts. Light paths (cp-52 on) start at a lamp and land on whatever pixel they project to, so many threads
add light to the same pixel at once. This checkpoint builds the buffer they add into: three unsigned integers per pixel,
added to atomically as fixed point with stochastic rounding, and folded into the running sums once a frame.

No scene. Nothing splats yet, so every image must stay byte-identical, and a test kernel checks the buffer under heavy
collisions instead.

## What changed

1. **`Shaders/Include/Paths/Splat.hlsl`**: `Splat(splats, pixelIndex, color, u)` scales the color by `SPLAT_SCALE`
   (1024 steps per unit), clamps it at `SPLAT_LIMIT` ($2^{24}$ steps), rounds with `floor(x + u)` and adds each
   channel with `InterlockedAdd` at byte address $12 i$, $12 i + 4$ and $12 i + 8$.
2. **`Shaders/Wavefront/Splat.compute`**: the `Fold` kernel adds each pixel's steps over 1024 to
   `_Accumulation[i].xyz` and stores zeros back. `SplatTest` exists only for the check.
3. **`SplatBuffer`** (`Runtime/Rendering/Accumulation/`): a raw `GraphicsBuffer` of three uints per pixel, zeroed
   whenever the render size reallocates it.
4. **`FoldStage`** (`Runtime/Rendering/Stages/`), recorded after every wave of the frame and only while accumulating.
5. **`PathTracerShaders.Splat`**, assigned in the asset in the same step. `IsComplete` now also requires `Shadow`, which
   it was missing, and the fields are checked in pipeline order.
6. **`Tools/Editor/SplatCheck.cs`**, menu *Tools/Spectral Path Tracer/Splat Check*.

## The math

### Why atomics

Resolve owns its pixel: thread $i$ handles slot $i$, which belongs to exactly one pixel, so a plain `+=` is safe. A
light path lands wherever its last vertex projects, and two threads that both read 5, add 1 and write 6 lose one of the
additions. `InterlockedAdd` makes the read, add and write one indivisible step.

### Why integers

HLSL's `InterlockedAdd` takes `int` and `uint` only, and a float atomic add isn't available on every backend Unity
compiles to, Metal among them. A float add can be faked with a compare-exchange loop, but under heavy contention (a
bright caustic focus, exactly what Ch7 is for) threads retry over and over.

Integers bring a second gift. Integer addition is associative, so the sum is the same in any order, and two runs give
the same bits. Float sums in a different order differ in the last bits, which would break the byte-identical checks
every checkpoint relies on.

### Stochastic rounding

A splat of $x$ steps stores $\lfloor x + u \rfloor$ with $u$ uniform in $[0, 1)$. Write $x = n + f$. The result is
$n + 1$ when $u \ge 1 - f$, which happens with probability $f$, and $n$ otherwise, so

$$E\left[\lfloor x + u \rfloor\right] = n + f = x.$$

Rounding to nearest is biased for every dim splat. A 0.3-step splat always becomes 0, so a dim region stays black no
matter how many samples it gets, and 0.7 always becomes 1, 43% too bright. Stochastic rounding trades that bias for a
little noise, with variance $f(1 - f) \le \tfrac14$ step per splat.

### The scale and the clamp

At 1024 steps per unit, a 32-bit sum holds $2^{32}/1024 \approx 4.2$ million units per pixel per frame. One splat is
capped at $2^{24}$ steps (16,384 units), so at least 256 maximum-size splats would have to hit one pixel in one frame
to wrap it. The fold empties the sums every frame, so they never build up past that.

The clamp is the one place bias can enter, and the architecture accepts it as documented. A splat brighter than 16,384
units loses the excess. Light paths divide by pdfs, so a rare path can carry a huge value, but at that size one splat
would already be a white-hot speck that no sample count averages away.

### XYZ in spectral mode

A light path splats what Resolve accumulates: XYZ in spectral mode and RGB otherwise. XYZ is radiance times the
matching functions, which are never negative, so it fits unsigned integers. Linear sRGB goes negative outside its gamut
(cp-48's filter overlap), and an unsigned sum can't hold that.

### How light tracing will use it

Explained at the learner's request, before the code. A light path starts on the lamp, passes through the slit and the
prism, and hits the screen. From each diffuse vertex it connects to the camera: it projects the point to a pixel, checks
that nothing blocks the line, and splats its light times the BSDF toward the camera and the camera's importance onto
that pixel. A delta vertex (glass, a mirror) can't connect, since only one direction leaves it. The splats wait in this
buffer until the fold adds them to the sums, and the sample count stays the camera's, since every camera sample is
paired with one light path. Camera paths and light paths can find the same light, so later checkpoints weight the two
with MIS.

## Decisions

**[Learn] Resolve uses a plain `+=`. Why do splats need atomics?** Many threads hit one pixel at once. Right. "Atomics
are faster" is backwards, since an uncontended plain write is cheaper. "Floats always need locking" is false, as
Resolve shows. Four wavelengths per splat don't need to change together, since each channel is its own sum.

**[Learn] Why integers rather than atomically added floats?** HLSL's atomic add only takes integers. The answer given was
that floats can't be summed in parallel. They can, but in an order that changes run to run, and float addition isn't
associative, so the result's last bits vary. That only makes the image nondeterministic, not wrong. The real constraint
is portability, and determinism is the bonus. Integers aren't more accurate (fixed point rounds too) and aren't
smaller (a uint and a float are both 4 bytes).

**[Learn] A splat worth 0.3 of a step. Which rounding stays unbiased?** Round up with probability 0.3. The answer given was
round to nearest, which turns every 0.3 into 0, so dim light vanishes forever, and every 0.7 into 1. Always rounding up
makes every dim region far too bright, and truncating is round to nearest's bias, only worse.

**[Decide] How should splats accumulate?** Fixed point with stochastic rounding (recommended). A compare-exchange float
loop is exact but stalls under contention, and 64-bit atomics are optional on several backends, a risk for the Windows
check.

**[Learn] In spectral mode, what does a light path splat?** XYZ. Right. Four lane values would need four wavelengths'
worth of matching later and can't be summed across different wavelengths. Linear sRGB goes negative, and luminance
alone loses the color.

**[Decide] How many steps per unit?** 1024 (recommended). 65,536 overflows after 65,536 units in a frame, which a bright
focus with thousands of splats could reach. At 16, dim splats are mostly rounding noise.

**[Decide] How is the buffer checked before light tracing exists?** A splat test kernel (recommended). Waiting for cp-53
would mix splat bugs with connection bugs, and a visual check can't see a sum that is off by a few steps.

**[Learn] Check: $x = 5.3$ and $u = 0.75$. What is stored, and how often should that happen?** 6. The answer said 75% of
the time, but the value of $u$ isn't the probability. 6 comes out whenever $u \ge 0.7$, 30% of the time, matching the
fraction 0.3.

**Decisions made without asking, recorded for the video:**

- **The three channels share one $u$.** Their rounding errors are correlated, which is why the check's channels agree
  exactly. Each channel is still unbiased, and a hue error of a step, $1/1024$, can't be seen.
- **The fold runs only while accumulating**, right after the last wave and before the stats readback, so a paused frame
  adds nothing. It costs one pass of 64-thread groups per frame.
- **The fold adds into the main accumulation buffer only.** Split screen's second image has no splat buffer of its own
  yet, and cp-52 decides whether light paths run in both modes.
- **A new splat buffer is zeroed with `SetData`.** A new GPU buffer holds whatever was in memory, and the first fold
  would add it.
- **The sample count in `w` is untouched by the fold**, so splats don't count as extra samples.
- **The check's noise bound is computed exactly.** It sums $f(1 - f)$ over every splat instead of using the
  $\tfrac14$ bound, which gives $\sigma \approx 208$ steps, not 250.
- **A style sweep across every checkpoint**, at the learner's request:
  - 145 comments lost the comma before so, since or which.
  - Eight one-statement blocks lost their braces, in `PathTracerFeature` and `SceneData.hlsl`.
  - Five doc blocks gained their missing param or return tags, with their text unchanged.
  - `SpectrumCheck` imports `System.Collections.Generic` instead of spelling it out.
  - The comment that joined clauses with a semicolon (in `ShadeStage`) was rejoined.

  Images are byte-identical after it.

## Verification

| Check | Result |
|---|---|
| Compile, every kernel re-imported | 0 errors, 0 warnings |
| Splat Check, whole steps (1 to 13 per thread, a million threads on 4 pixels) | all 12 sums exact, e.g. 1,750,003 against 1,750,003 |
| Splat Check, fractional steps (times 0.37) | off by 0.02, 0.18, 1.39 and 0.81 sigma, with $\sigma = 208$ steps out of about 647,500 |
| Splat Check, two runs | 0 of 12 values differ |
| Cornell spectral and RGB, ColorChecker at 16 samples, the fold running | byte-identical to cp-48 |
| The same after the style sweep | byte-identical |
| Console after rendering | empty |
| Windows (DX12) | still deferred, see below |

**Not yet tested**: the fold adding real light into an image, since nothing splats into the live buffer until cp-52.

**Windows check.** cp-51 is one of the roadmap's DX12 checkpoints, since `RWByteAddressBuffer.InterlockedAdd` is where
backends differ. It is still deferred from cp-18, to be run on a Windows machine before cp-56.

## Shots to capture

- [ ] Splat Check's console: a quarter million threads per pixel, every whole-step sum exact.

## Explainers to build (Manim)

- Two threads reading 5, both writing 6, and one addition lost. Then the same with an atomic add.
- A number line between 5 and 6: $u$ sliding across $[0, 1)$, the 30% of it past 0.7 lighting up 6, and the
  average settling on 5.3.
- A lamp's beam through the slit and prism, landing on the screen, each hit projecting a line to the camera and
  dropping light into a pixel's bucket.
