# cp-58-double-counting

Goal. Show why path tracing and light tracing can't just be added. Each is an unbiased estimator of the whole image, so their
sum is twice the image, and their average is wrong wherever only one of them can find the light. A `Strategy` setting renders
all four ways (Path Tracing, Light Tracing, Sum, Average), and MirrorBox in a 2 by 2 grid shows the problem MIS solves in cp-59.

## What changed

1. **`Strategy` setting**, replacing the Light Paths and Light Tracing checkboxes:
   - Path Tracing: camera paths alone (the default, and the old Light Paths off).
   - Light Tracing: light paths alone, camera paths only counting samples (the old Light Tracing).
   - Sum: both at full weight (the old Light Paths on).
   - Average: both at half weight (new).
2. **`RenderParams`** stores the strategy and derives `LightPaths`, `LightTracing`, `CameraWeight` and `LightWeight` from it.
   The renderer's wave loop didn't change.
3. **The weights** are applied where each estimator enters the sums: Resolve multiplies the camera paths' color by
   `_CameraWeight`, and Fold multiplies the splats by `_LightWeight`. Both are 1 except 0.5 for Average, and the sample count
   still goes up by 1 per sample.
4. **The settings inspector** hides Max Light Vertices in Path Tracing mode.

For the earlier demos, "Light Paths on" now reads "Strategy Sum". PrismBeam and TwoPrisms are exact in Sum (cp-56): each
piece of their light is found by only one estimator.

## The math

### Two unbiased estimators

Path tracing with NEE and light tracing each estimate the pixel integral $I$:

$$E[I_{cam}] = I, \qquad E[I_{light}] = I, \qquad E[I_{cam} + I_{light}] = 2I .$$

A light transport path such as lamp $\to$ back wall $\to$ eye is built by both. A camera path builds it from the eye and closes it with
NEE at the wall. A light path builds it from the lamp and closes it with the camera connection at the wall. Each counts it
at full weight.

### What a valid combination needs

Veach's combination of strategies $s$ weights each sample by $w_s(\bar x)$, a function of the path:

$$I = \sum_s E\!\left[ w_s(\bar x)\, \frac{f(\bar x)}{p_s(\bar x)} \right] \quad\text{when}\quad \sum_s w_s(\bar x) = 1 \text{ for every path } \bar x .$$

The weights split each path's light between the strategies, and the shares add to one copy. They may differ path by path.
Strategies that can't make a path ($p_s = 0$) take no share, so the others must take all of it.

- **Sum** is $w = 1, 1$. The shares add to 2 wherever both strategies reach.
- **Average** is $w = \tfrac12, \tfrac12$. That's right where both reach, but on a mirror seen by the camera light tracing
  never reaches, so the image keeps only $\tfrac12 I$.
- **MIS (cp-59)** picks the weights from the pdfs, $w_s = p_s / \sum_t p_t$. It is 1 for camera paths on the mirror, where
  light tracing's pdf is 0, and close to 1 for light paths on the caustic, where they are far more likely.

### Why light tracing can't see the mirror

A light path reaches the image by a shadow ray from a vertex to the pinhole, weighted by the BSDF toward the camera. A
mirror's or glass's BSDF is a delta, nonzero in one exact direction, so a connection from a delta vertex is always 0. A light
path bouncing off the mirror would also have to hit the pinhole exactly, which has probability 0. On those pixels
$E[I_{light}] = 0$, and the light-traced image shows black balls. It's correct behavior for that estimator, and the reason
strategies need per-path weights.

## Free or built?
- **Sum, Average and Path Tracing views** make no new effect. They are tier 4 machinery that shows why two estimators cannot just be added, which MIS fixes in cp-59.

## Decisions

**[Learn] Why does path tracing plus light tracing come out 2x too bright in the Cornell box?** Each is already the full
answer: both are unbiased, so the sum expects $2I$. The answer given was that the splat buffer doubles. But its rounding
$\lfloor x + u \rfloor$ averages to $x$, an error of 0 steps, and a wall pixel's 0.3 per sample is about 300 steps, so even
a full extra step would be 0.3%. SplatCheck (cp-51) showed whole steps summing exactly.
- *Light tracing is too bright:* alone it matches path tracing to 4 decimals (cp-53). No $1/N$ is missing, since
  $W_e = 1/(A\cos^4\theta)$ spreads each path's power over the image.
- *Fold adds the camera light again:* Fold only adds the splats to the sums. With no light paths the image is byte-identical
  to cp-51.

**[Learn] Camera times 0.5 and splats times 0.5: what happens to MirrorBox's mirror ball?** Half as bright as it should be, measured
0.5000. The answer given was "correct, since 0.5 + 0.5 = 1". That would hold only if both estimators averaged to $I$ on
that pixel, and light tracing gives 0 on delta surfaces.
- *Black:* camera paths see the mirror fine, reflecting deterministically and then doing NEE at the wall.
- *Twice as bright:* the mirror shows only the camera estimator's light. 2x is Sum on the diffuse walls, while the mirror
  stays 1x, so in Sum the reflection looks dimmer than the room.

**[Learn] For a path both strategies can make, what weights keep the image unbiased?** Any two that sum to 1 for that path.
The answer given was weights proportional to brightness. A sample's brightness is its random value $f/p$, and weighting by
it breaks the sum-to-1 rule. Raising bright samples' weight pushes the mean up and makes fireflies worse, and lowering it is
clamping, which darkens. The idea close to it is right, though: weight by how likely each strategy is to make the path, its
pdf, which is cp-59's balance heuristic.
- *1 and 1:* that's Sum, shares adding to 2.
- *Only 0.5 and 0.5:* one valid choice where both strategies reach, but not required, and wrong where only one does.

**[Decide] What does cp-58 build?** A Strategy setting and a grid (recommended, chosen).
- It gives one dropdown that cp-59 extends with MIS, and a 2 by 2 picture of the 2x walls, the half-dark balls and each
  strategy's noise.
- It costs a small refactor, two bools to one enum. The local settings asset loses its Light Paths value.
- *Docs only* couldn't show Average, the mode that shows the per-path problem.
- *Skip to MIS* would make the weights look like a formula with no motivation.

**Question during the round: why is light tracing all black, and is that bad?** Only the balls are black: the delta
connection above. The walls, floor and caustic match path tracing. It's the light estimator's blind spot, and the black
bands at the image's sides are the letterbox, the same in every mode.

**Question during the round: have we done bidirectional path tracing yet?** Not yet. We have two of its strategies, camera
paths with NEE (one light vertex) and light tracing (one camera vertex). cp-59 adds MIS weights, cp-60 connects every camera
vertex to every light vertex, and cp-61 shows what each strategy contributes.

**Decisions made without asking, recorded for the video:**

- **One enum, not a third checkbox.** The four modes are exclusive, and cp-59 adds MIS as a fifth value. Two bools allowed a
  meaningless state (Light Tracing on, Light Paths off) that `RenderParams` had to patch over.
- **The weights where each estimator enters the sums**, Resolve for camera paths and Fold for splats, as loose uniforms
  beside `_RayCount` and `_PixelCount`. There's no frame constant change, so no header regeneration. MIS will weight each
  contribution where it's made, and Average stays a constant.
- **Two weights, `CameraWeight` and `LightWeight`**, even though they're equal, so the code mirrors $w_{cam} + w_{light} = 1$.
- **The weight skips AOVs**, sitting inside Resolve's `_Aov == AOV_NONE` branch, since AOVs are data, not light.
- **Max Light Vertices is hidden in Path Tracing mode**, as no light paths run there.
- **Light vertices 4 for the measurements**, matching the camera paths' 4 bounces, as in cp-53, so the strategies cover the
  same path lengths.
- **Noise as relative RMSE against each mode's own 1024-sample render**, which measures noise apart from each mode's bias.
  The 1024-sample references hold some noise of their own, about a quarter of the 64-sample noise, so the numbers are a
  little high for every mode.
- **The grids tiled by a script** with drawn labels, saved to `Recordings/Stills/` (git-ignored) as slide material, rather
  than a new in-editor tool. The Strategy dropdown already switches modes live for the presentation.

## Problems hit

- **The first caustic measurement read the lamp.** The dumped means run bottom-up, so "the bottom rows" picked the ceiling,
  and the caustic ratio came out 1.0000 because the lamp seen directly is identical in both estimators. Counting rows from the
  bottom found the real caustic (677 pixels under the glass ball).

## Verification

| Check | Result |
|---|---|
| Compile, 13 kernel files, console | no messages |
| Cornell spectral and RGB, ColorChecker, Path Tracing | byte-identical to cp-51 |

MirrorBox, spectral, 4 bounces, 1024 samples, each mode over Path Tracing:

| Region | Light Tracing | Sum | Average |
|---|---|---|---|
| Diffuse pixels (240,404) | 0.9988 | 1.9988 | 0.9994 |
| Mirror and glass pixels (30,984) | 0.0000 | 1.0000 | 0.5000 |
| Floor caustic (677) | 0.991 | 1.991 | 0.996 |

The caustic's 0.9% is the path-traced reference's own noise there.

Noise at 64 samples, relative RMSE (back wall and plain floor corrected in cp-59, see below):

| Mode | Back wall | Plain floor | Caustic | Mirror and glass |
|---|---|---|---|---|
| Path Tracing | 0.210 | 0.322 | 0.661 | 0.482 |
| Light Tracing | 0.082 | 0.080 | 0.027 | (black) |
| Sum | 0.113 | 0.166 | 0.333 | 0.482 |
| Average | 0.113 | 0.166 | 0.333 | 0.482 |

- Light paths beat camera paths 24x on the caustic and about 2.6x on the back wall, and only camera paths see the balls.
  Neither strategy wins everywhere.
- Sum and Average have the same relative noise, since Average is Sum halved.
- A fixed half and half is worse than the better strategy alone. On the back wall it's 0.113 against light tracing's 0.082,
  and on the caustic it keeps half of path tracing's speckle. Per-path weights (cp-59) can do better than both.

**Correction (cp-59).** The first version of this table measured the back wall in a box that, with the dumped rows
running bottom-up, also covered the tops of both balls (10,473 delta pixels). It read 0.310, 0.108 and 0.200. The table
above uses a box on the wall alone and adds the plain floor.

## Shots to capture

- [ ] The 2 by 2 grid at 64 samples (`strategies-64.png`): the noise, the caustic speckle in Path Tracing and Average.
- [ ] The grid at 1024 samples (`strategies-1024.png`): Sum's bright walls, Average's dim balls.
- [ ] One live take on MirrorBox flipping the Strategy dropdown: Path Tracing, Light Tracing, Sum, Average.

## Explainers to build (Manim)

- One light path lamp $\to$ wall $\to$ eye, drawn twice: built from the eye with NEE, and from the lamp with a camera connection.
  Two counts of one path.
- A shadow ray from a mirror vertex toward the pinhole, with the delta lobe pointing elsewhere: weight 0.
- Weights as two bars per path that must stack to exactly 1: Sum stacks to 2, Average stacks to $\tfrac12$ on the mirror.
