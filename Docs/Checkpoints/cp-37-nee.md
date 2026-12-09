# cp-37-nee

Goal. Stop waiting for paths to stumble onto the lamp. At every bounce, pick a point on a light, ask whether anything
blocks the straight line to it, and add the light it sends if nothing does. This is next-event estimation (NEE). The
image it converges to doesn't change, but the Cornell box needs about eight times fewer samples to reach the same
noise.

Every scene with a quad or sphere light uses it automatically. Infinite planes and the sky can't be sampled this
way, so they are still found by bounces, which is why both furnaces render exactly as before.

## What changed

1. **Light table.** `LightTable` (Scene/Compilation) asks each emissive shape `TryGetLight` and keeps the ones that
   answer with a `GpuLight`: the shape's unit form to world (`ShapeToWorld`), its `LightShape` (quad or sphere), its
   object index and its world area. Each shape's `GpuObject.LightId` points back into the table, -1 otherwise.
   `TracedQuad` and `TracedSphere` override `TryGetLight`. A stretched sphere says no and warns once, and planes say no
   silently.
2. **Sampling a light.** `Lights.hlsl` picks a light uniformly (`SelectLight`) and a point uniformly on its surface
   (`SampleLightPoint`): the unit square $[-\tfrac12, \tfrac12]^2$ for a quad, `SampleUniformSphere` for a sphere,
   pushed through `ShapeToWorld`. `AreaToSolidAngle` turns its pdf per square meter into a pdf per steradian.
3. **NEE in Shade.** `Paths/NextEvent.hlsl` `SampleDirectLight` builds a `GpuShadowRay` with the light it would add.
   Shade calls it before the bounce, only below the bounce cap, and puts the ray in a new shadow queue.
4. **Shadow kernel.** `Shadow.compute` runs after Args at every depth below the cap. It traces each queued shadow ray
   with an any-hit loop (`Occluded` in `Trace.hlsl`) and adds the ray's light to its path if nothing is in the way.
5. **Suppression.** A new path flag, `SampledLights`, marks a path whose last vertex did NEE. When such a path's
   bounce hits a light in the table, Shade skips that light's emission, since the shadow ray already counted it.
6. **Plumbing.** `QueueOffsets` names every byte offset in the counter and args buffers (it replaces `PathBuffers`'
   two private offsets). The counter buffer grew to 3 uints and the args to 7. Sampler slots 4 to 6 hold the light
   pick and the point. `ShadowStage` records the pass.
7. **Architecture review.** The checkpoint also ran a review for type switches and copied code. Two shared helpers
   came out of it: `Editor/Spectra/Cielab.cs`, the Lab conversion that `SigmoidFit` and `Metamers` each had a copy
   of, so cp-36's own `Metamers.Lab` is gone; and `Editor/Accumulation/GameViews.Repaint`, which three editor tools
   had copied. The static tool hooks are documented in Architecture R14. Later refactors are scheduled in the Roadmap.

## The math

### What a bounce estimates

The light leaving a surface point $x$ toward the camera is the rendering equation's integral over incoming directions,

$$L_o(x, \omega_o) = L_e(x, \omega_o) + \int_{H^2} f(x, \omega_o, \omega_i)\, L_i(x, \omega_i) \cos\theta_x \, d\omega_i .$$

A path tracer estimates the integral with one sampled direction, $f L_i \cos\theta_x / p(\omega_i)$. With
cosine-weighted sampling of a Lambertian surface, $p = \cos\theta_x / \pi$ and $f = \rho / \pi$, so the estimate is
just $\rho\, L_i$. That is unbiased, but $L_i$ is zero for nearly every direction in a box lit by a small lamp.

### Why the box is so noisy without NEE

The Cornell lamp is $0.13 \times 0.105 = 0.01365\ \text{m}^2$, 0.549 m above the floor. Seen from the middle of the
floor it covers a solid angle of about $A \cos\theta_y / d^2 = 0.01365 / 0.549^2 \approx 0.0453$ sr, and a cosine
bounce lands in it with probability

$$P_{\text{hit}} \approx \frac{\cos\theta_x}{\pi}\,\Omega \approx \frac{0.0453}{\pi} \approx 1.4\% .$$

So the estimate is a lottery: 98.6% of bounces return 0 and 1.4% return $L_e / 0.014$. A variable that is $c/p$ with
probability $p$ and 0 otherwise has relative standard deviation $\sqrt{(1-p)/p} \approx 8.3$ per sample. That is the
speckle.

### Sampling the light instead

Rewrite the direct part of the integral over the light's surface $A$ instead of over directions. A small patch $dA$
at $y$, at distance $d$ and tilted by $\theta_y$ from the line back to $x$, covers the solid angle

$$d\omega = \frac{\cos\theta_y}{d^2}\, dA ,$$

so the direct light at $x$ is

$$L_{\text{direct}}(x, \omega_o) = \int_A f(x, \omega_o, \omega_i)\, L_e(y, -\omega_i)\, V(x, y)\, \frac{\cos\theta_x \cos\theta_y}{d^2}\, dA_y ,$$

with $V$ = 1 when nothing blocks the segment and 0 otherwise. Picking light $\ell$ with probability $P(\ell)$ and a
point on it with density $p_A$ per square meter gives one sample

$$\Delta L = \beta\, \frac{f\, L_e \cos\theta_x}{p_\omega\, P(\ell)}\, V, \qquad p_\omega = p_A\, \frac{d^2}{\cos\theta_y} ,$$

where $\beta$ is the path's throughput so far. That is the code exactly:

```hlsl
float pdf = AreaToSolidAngle(lightSample.PdfArea, distanceSquared, cosLight) * lightPdf; // p_A d^2 / cos(theta_y) * P(l)
shadow.Contribution = throughput * f * emitted * cosSurface / pdf;
```

and the Shadow kernel applies $V$. Here $P(\ell) = 1/N$ for $N$ lights and $p_A = 1/\text{Area}$.

From the middle of the floor, every point on the lamp has $\cos\theta_x$ and $\cos\theta_y$ above 0.99 and nearly
the same $d$, so every sample returns almost the same value: the relative standard deviation drops from 8.3 to about
0.01 for that pixel's direct light. Walls see the lamp at a slant, so their gain is smaller, but every sample still
finds the lamp.

### Not counting the lamp twice

After NEE, the bounce is still sampled, and 1.4% of the time it hits the lamp too. Both are estimates of the same
direct light, so adding both counts it twice. The rule:

- Emission found by a bounce from a vertex that did NEE is skipped when the surface is in the light table.
- Emission at depth 0 (the camera seeing the lamp) always counts, since no vertex before it did NEE.
- The sky and emissive planes always count, since NEE never samples them.

Each light path is then counted by exactly one technique. A vertex whose sample faced away (contribution 0) still
sets the flag, because NEE's average already includes those zeros. Chapter 7's MIS replaces this all-or-nothing
rule with weights.

### Which bounces get NEE

NEE at depth $k$ stands in for emission found at depth $k + 1$. Shade adds emission up to depth `MaxBounces`, so
NEE runs only while $k <$ `MaxBounces`, which keeps the same path lengths as before.

### Points on a light

- **Quad.** `ShapeToWorld` maps the unit square to the world, so its columns $c_0$ and $c_1$ are the two edges and
  the area is $|c_0 \times c_1|$. A linear map stretches every bit of a flat square by the same factor, so a uniform
  point stays uniform.
- **Sphere.** `SampleUniformSphere` takes $z = 1 - 2u_x$ and $\phi = 2\pi u_y$. By Archimedes' hat-box theorem, equal
  bands of $z$ have equal area, so the point is uniform with $p_A = 1/(4\pi r^2)$. About half of those points face
  away from $x$ and return 0, which cp-39's cone sampling fixes.
- **Stretched sphere.** For an ellipsoid $M$ applied to the unit sphere, the area stretch at normal $n$ is
  $|\det M|\,|M^{-\top} n|$, which changes with $n$. Uniform points on the sphere bunch up where the stretch is
  small, so $1/\text{Area}$ would be the wrong pdf. Such a sphere stays out of the table and is found by bounces.

## Free or built?
- **Quick, clean light from small lamps** is tier 4. NEE adds no effect. The image it converges to is the same, and the shadow rays only make a small lamp findable in far fewer samples.

## Decisions

**[Learn] Without NEE, why is the Cornell box so much noisier than a scene lit by a big sky?** Small target for a
random bounce. Right. A cosine bounce hits the lamp with probability about its cosine-weighted solid angle, 1.4% from
the floor, so the estimate is a rare large value and many zeros (relative std about 8.3 per sample). Overflow isn't
it, since the accumulation is float and nothing clamps before Display. More bounces add indirect light but don't make
the lamp easier to hit. Roulette only starts at depth 1 and reweights the survivors, so it adds a little noise but
doesn't throw light away on average.

**[Learn] What turns a pdf per unit area into a pdf per unit solid angle?** Multiply by $d^2/\cos\theta_y$. Right.
A patch $dA$ covers $d\omega = \cos\theta_y\, dA / d^2$ as seen from $x$, and a density per unit of solid angle is
higher by the inverse factor. $\cos\theta_y / d^2$ is that factor upside down. $1/d^2$ forgets that a tilted light
looks smaller. $\cos\theta_x$ doesn't belong in the pdf, since it is the cosine in the rendering equation itself,
which the estimate multiplies by separately.

**[Learn] Why can't NEE sample the furnace's infinite planes?** Infinite area, so no uniform pdf. Right. A uniform
point would need density $1/A$ with $A$ infinite. Planes do have a normal everywhere, and occlusion and float range
aren't the problem. They stay found by bounces, which is also why both furnaces are unchanged.

**[Learn] NEE sampled the lamp, then the bounce from the same point hits the lamp too. What happens to that
emission?** Ignore it. Right. NEE already estimated all of that lamp's direct light at this point, so adding it again
counts it twice, and the image gets too bright near the lamp. Adding half of each is unbiased but keeps half of the
noisy estimator, and weighting by the pdfs instead is MIS (Chapter 7). Ending the path at a light would lose every
bounce of light after it.

**[Learn] What is a quad light's world area?** $|c_0 \times c_1|$. Right. The cross product's length is the area of
the parallelogram the two edges span, even when the transform skews it. $|c_0||c_1|$ is only right for a rectangle,
and `Size.x * Size.y` ignores the transform's own scale. The determinant measures volume, which is zero for a flat
square.

**[Learn] Why can't a stretched sphere use `SampleUniformSphere` with $1/\text{Area}$?** The stretch isn't uniform in
area. Right, the factor $|\det M|\,|M^{-\top}n|$ changes over the surface, so the points aren't uniform. The missing
closed-form area (elliptic integrals) is a smaller issue that numeric integration would solve, and the normal comes
from the quadric, so it is already right.

**[Decide] What happens to an emitter NEE can't sample?** Leave it out and warn once. It is still found by bounces,
correct but noisier, and the warning tells a scene author why that lamp is noisy. Planes stay silent since they never
can be lights. Leaving it out silently would leave the noise unexplained. Sampling it as if uniform would be biased.

**[Decide] Where does the light-table code live?** A `LightTable` class, like `MaterialTable` and `WavelengthTable`.
It owns the GPU buffer and the warning set, and `SceneCompiler` only asks it for a `LightId`. A few lines inside
`SceneCompiler.Rebuild` would have been less code, but the compiler would grow again.

**Why does each shape answer `TryGetLight` instead of the table checking `is TracedQuad`?** A type check in the table
would need a new branch for every light shape. With a virtual, a new shape brings its own light, and the table never
changes. The rule now applies to the whole codebase: behavior that differs per type lives on the type or in data.

**[Learn] Which throughput does NEE multiply: before or after this vertex's bounce weight?** Before. Right. The
light NEE finds reflects at this vertex and travels back along the path so far, so it pays this vertex's BSDF through
$f$ in the estimate. The bounce weight belongs to the next segment, which NEE's light never travels, so multiplying it
in would apply this vertex's albedo twice. The order isn't just noise, it changes the mean. NEE also runs before
roulette, since roulette decides whether the next segment exists and NEE doesn't use it.

**[Learn] Why does the shadow ray stop just short of the light point?** Only things between $x$ and $y$ block. Right.
Traced to its first hit, the ray would hit the light itself, or anything behind it, and call the light blocked. Both
ends step off their surfaces with `OffsetRayOrigin`, so neither surface counts as a blocker. The early stop also
saves time, but that's a bonus. Starting on $x$ is handled by the offset, and the GPU loop always ends because it
loops over objects, not distance.

**[Learn] Why do shadow rays get their own queue and kernel?** Smaller, more uniform kernels. Right. Shade stays
lighter on registers, and every Shadow thread runs the same tight any-hit loop. Chapter 7's connection rays will
reuse the same queue. Tracing inside Shade would see the same static scene, so it would also be correct, and HLSL
nests loops without trouble. The radiance add needs no atomics because each slot has one path and one shadow ray.

**[Learn] A light sample faces away, contribution 0. Does the vertex still set the "did NEE" flag?** Yes. Right.
A zero is a legitimate sample of NEE, and NEE's average already includes the zeros. Letting the bounce count the
light whenever NEE returned zero would add light on top of an average that already covered it, which is too bright.

**Why pick lights uniformly?** Every current scene has one light. cp-38 replaces it with an alias table weighted by
power, and `SelectLight` is the only place that changes.

**Why new sampler slots (4 to 6) for the light?** The BSDF and roulette keep their slots, so their random numbers
don't move. With the light count at 0 every path is drawn exactly as before.

**Why a `QueueOffsets` enum?** The shadow queue added three more offsets shared by C# and HLSL. One generated enum
keeps them in one place, replacing two private constants in `PathBuffers` and magic numbers in Args.

## Verification

Spectral, 960 by 540, 16 bounces. "No NEE" is the same build with the light-count test in Shade turned off, so the
two differ only in NEE. The references are cp-30's 2048-sample renders, made without NEE.

| Check | Result |
|---|---|
| Light table per scene | Cornell, BlackbodySweep, SodiumBox: one quad of 0.01365 m$^2$; ColorChecker, Metamers: 0.64 m$^2$; both furnaces: none |
| Uniform sphere of scale 2 / stretched sphere | area $4\pi$ / left out with one warning |
| Both furnaces | mean off by 0.00002 and 0.00018 (cp-34: 0.00002 and 0.00017) |
| Cornell, 64 samples, relMSE and RMSE | 0.266 and 0.079 without NEE, 0.033 and 0.029 with: **8.1 times less relMSE** |
| BlackbodySweep (1800 K), 64 samples | 0.322 and 0.128 without, 0.034 and 0.042 with: 9.4 times |
| SodiumBox at Light Share 1, 64 samples | 0.345 and 0.122 without, 0.032 and 0.040 with: 10.9 times |
| Cornell at 1024 samples, NEE over no NEE, whole image | r 1.0000, g 0.9997, b 0.9998 |
| Same, in 48 blocks of 120 by 90 | 0.988 to 1.015 |
| Noise calibration: no NEE over the cp-30 reference, 48 blocks | 0.988 to 1.022 (NEE over it: 0.986 to 1.019) |
| Sphere light (radius 5 cm), 1024 samples, NEE over no NEE | whole image 0.9999 / 0.9998 / 0.9998, blocks 0.982 to 1.012 |

The relMSE with NEE is near the floor the references can measure. A 2048-sample reference without NEE carries a
relMSE of about $0.266 \times 64 / 2048 \approx 0.008$ of its own, so NEE's true gain at 64 samples is closer to ten
times.

**Unbiased.** Whole-image brightness agrees to 0.03%. The block ratios spread about $\pm 1.5\%$, the same spread as
two renders without NEE against each other, so that spread is sampling noise, not bias. A double count would make the
blocks near the lamp several percent too bright, and a missing $\cos\theta_y$ would shift the whole image.

The furnace planes' last digit moved by 0.00001, which comes from float rounding in the recompiled Shade: those scenes
have no lights, and the 8-bit images were byte-identical in round 3.

## Problems hit and fixes

- Adding the `Shadow` field to `PathTracerShaders` rebuilt the renderer before the asset held the shader. The
  constructor threw, and URP's retries only reported "Blitter is already initialized". Assigning the shader and calling
  `Blitter.Cleanup()` once fixed it. A new stage's shader field now gets assigned in the same step as the compile.
- Metal warned of a "potentially uninitialized variable" in `SampleDirectLight` from an early return.
  It now has a single return after an `if (facing)` block.
- `sample` is an HLSL keyword, so the light sample variable is `lightSample`.

## Shots to capture

- [ ] The Cornell box at 16 samples, NEE off and on, in a wipe. The no-NEE side is mostly black speckle.
- [ ] The same with a sphere lamp, ceiling lit from below the lamp.
- [ ] A floor point with one shadow ray to the lamp, then the same point with a hundred random bounces, most missing.

## Explainers to build (Manim)

- A patch of lamp at distance $d$ tilting away, its solid angle shrinking as $\cos\theta_y / d^2$.
- The lottery: 1.4% of bounces hit the lamp, against one shadow ray every time.
- A path's vertices, each sending a shadow ray, and the bounce that hits the lamp being crossed out (suppression).
