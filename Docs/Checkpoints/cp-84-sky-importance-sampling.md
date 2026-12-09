# cp-84-sky-importance-sampling

Goal. Make matte surfaces lit by the HDRI sky converge. Without importance sampling (cp-83), a white floor under a studio photo
was grainy, because random bounces rarely hit the photo's small, bright softboxes. Now next-event estimation can aim at the
photo, with the brightest parts picked most often.

## What changed

1. **`EnvironmentMap.BuildDistribution`** builds two tables when the photo is baked:
   - each row's CDF over its texels;
   - a CDF over the rows.

   A texel's weight is its luminance times $\sin\theta$, the sphere area its row covers. They're uploaded as `_EnvironmentRows`
   and `_EnvironmentColumn`.
2. **`SceneCompiler.EnvironmentPick`** is the sky's share of next-event picks: 0 without a photo, 1 with no lamps, otherwise
   0.5. It reaches the GPU as `_EnvironmentPick`, in a frame-constant slot that was padding.
3. **`Sky.hlsl`**:
   - `FindInterval`, a binary search on a CDF;
   - `SampleEnvironment`, which picks a row, then a texel, then a uniform point in it;
   - `EnvironmentDirection`, the inverse of `EnvironmentUv`;
   - `EnvironmentTexelPdf` and `EnvironmentPdf`, the pdf per steradian read from the same tables.
4. **`NextEvent.hlsl`**: `SampleDirectLight` now picks the sky (`SampleSkyLight`) with probability $p_{sky}$, and otherwise a lamp
   (`SampleLampLight`, the old body).
5. **`Lights.hlsl`**: `LampShare()` $= 1 - p_{sky}$ multiplies every lamp next-event pdf: in the NEE sample, `LampHitWeight` and
   `MisFirstLightHit`. Light tracing's pick pdfs don't change, since light paths never start from the sky.
6. **`Mis.hlsl`**: `SkyHitWeight` weights the sky a camera path finds by escaping. **Shade**:
   - runs next-event estimation when there are lamps *or* a photo;
   - weights escapes with `SkyHitWeight`.

## Free or built?

- **Tier 4 machinery.** It changes no image, only how fast the HDRI-lit ones converge.

## The math

### Picking a direction

The weight of texel $(x, y)$ is $w = Y(x, y)\,\sin\theta_y$, where $Y$ is luminance and $\theta_y$ is the row's angle from the
pole. Pick a row with probability equal to its share of the total, then a texel with its share of the row. Then pick a uniform
point inside the texel. The pdf over the photo's $(u, v)$ is

$$p(u, v) = p_{row}\,p_{texel \mid row}\,W H$$

and a direction's pdf per steradian follows from the Jacobian $d\omega = 2\pi^2 \cos(\text{latitude})\,du\,dv$:

$$p(\omega) = \frac{p(u, v)}{2\pi^2 \cos(\text{latitude})}$$

The $\sin\theta$ in the weight cancels this cosine, so the pdf stays finite at the poles. Sampling and evaluation read the same
tables, so they agree exactly. Recomputing the pdf from the half-float texture would have biased it slightly.

### Weights

The conventions are SmallVCM's.

- **Next-event estimation at the sky:** `NextEventWeight` with no light-tracing term (emission pdf 0), so it's the two-way
  balance $\frac{p_{NEE}}{p_{NEE} + p_{BSDF}}$.
- **A bounce escaping to the sky, in MIS mode:** $\frac{1}{1 + p_{sky}\,p(\omega)\cdot\text{MisVcm}}$, where MisVcm is
  $1/p_{BSDF}$ after the last bounce. A delta bounce sets it to 0, so glass and mirrors keep the whole weight.
- **A bounce escaping to the sky, in path tracing mode:** the same all-or-nothing rule as lamps. A vertex that did next-event
  estimation doesn't count the sky again on escape.
- **The lamps** share the picks, so their next-event pdf gains $1 - p_{sky}$. That's exactly 1 without a photo, so every
  existing image is unchanged.

## Decisions

**[Decide] Add importance sampling now?** Yes (recommended, chosen), after seeing the grainy floor in cp-83.

### Decisions made without asking

- **Luminance weights**, so the eye's brightest parts get the most samples.
- **A fixed 0.5 share** between the sky and lamps when both exist. It's simple and unbiased. A power-based share would help
  scenes where one dominates.
- **Binary searches over CDFs**, not alias tables. Eleven steps per pick on a 2k photo, and the pdf comes straight from CDF
  differences.
- **No light paths from the sky.** Light tracing, joins and the pulse ignore the photo. It's found by camera paths only, as
  before.
- **`SampleDirectLight` is a single-return dispatcher.** The first version's early return drew a Metal "potentially
  uninitialized" warning.

## Problems hit

- **The closed-form check came out at 0.7548 of the expected value**, the same factor on all three channels. The test
  material's "0.8" albedo is an sRGB-encoded color, which decodes to 0.6038 linear, and $0.6038 / 0.8 = 0.7548$. With the right
  albedo, both modes match.
- **The photo's vertical orientation had to be checked directly.** Its first stored rows are bright, which looked like the
  ceiling. Looking straight up showed the renderer, the sampling tables and the photo all agree: this studio has a dark ceiling
  and a bright white floor.
- **A Metal warning from the early return**, fixed by the dispatcher.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console after rendered frames | clean |
| 12 regression scenes, no photo sky | byte-identical (GlassDragon's same 61 one-level pixels) |
| White matte floor (linear albedo 0.6038) under Studio Small 09, RGB, 64 samples, 1 bounce | path tracing 0.50080, MIS 0.50072, closed form $\frac{\rho}{\pi}E = 0.50077$ (within 0.01%) |
| Looking straight up at the photo, RGB and spectral | 0.0196, matching the photo's top rows (0.0207) |
| Glass dragon under Studio Small 09, 128 samples, a floor patch | standard deviation 36.9 down to 12.8 levels, 8.3 times less variance |
