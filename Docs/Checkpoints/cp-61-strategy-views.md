# cp-61-strategy-views

Goal. Show what each BDPT strategy contributes: one $(s, t)$ split alone, live, and Veach's classic grid of every split by
path length. This completes Ch7. Strategy MIS renders the full image, and each view shows one strategy's share of it, or
what that strategy finds alone.

## What changed

1. **Show One Strategy** (with $s$, $t$ and Weighted), shown in the inspector only under Strategy MIS. The values travel
   in the three spare frame constants, now `_ViewLightVertices`, `_ViewCameraVertices` (0 shows every strategy) and
   `_ViewWeighted`, so the constant buffer stays 272 bytes.
2. **`ViewedWeight(weight, s, t)`** in `Mis.hlsl`. It wraps the weight at every place light is added, and returns the
   weight for every strategy when the view is off, the weight (or 1, unweighted) for the strategy shown, and 0 for the rest.
3. **`PathTracerOverrides`** gained `Strategy`, `StrategyView` and `StrategyViewWeighted`, so a tool can force them.
4. **`StrategyGrid`** (Tools), a Play Mode component like ContactSheet. It renders every $(s, t)$ up to Max Segments and
   saves one labeled grid.
5. **`TileSheet`**, ContactSheet's tiling and pixel-font labels moved into a shared class (the comments verbatim), plus
   glyphs for `s`, `t`, `w` and space.

## The math

### Naming a strategy

A strategy that makes a path of $k$ segments takes $s$ vertices from the light side and $t$ from the camera side, with
$s + t = k + 1$. The lamp point and the pinhole both count. A vertex is on the light side when it was made by sampling the
light or by a light path's bounce, and on the camera side when the camera ray or a camera bounce made it.

| Where light is added | $(s, t)$ |
|---|---|
| A camera path hits a lamp (or the sky) at depth $d$ | $(0,\ d + 2)$ |
| NEE at camera depth $d$ | $(1,\ d + 2)$ |
| A join, light depth $d_l$ to camera depth $d$ | $(d_l + 1,\ d + 2)$ |
| A light vertex at depth $d_l$ splatted to the camera | $(d_l + 1,\ 1)$ |
| A lamp point splatted to the camera | $(1, 1)$ |

For the Cornell wall lit directly (camera $\to$ wall $\to$ lamp, 2 segments) that gives three strategies: the lamp hit
$(0, 3)$, NEE $(1, 2)$ and light tracing $(2, 1)$.

### Which strategies can make a path

A split joins the two sides across one segment, and both ends must be able to scatter light along it. A delta vertex
(mirror, glass) can only scatter in its one exact direction, so no split can join at one. MirrorBox's caustic path, lamp
$\to$ glass $\to$ glass $\to$ floor $\to$ camera, has five splits:

| Split | Joins at | Possible |
|---|---|---|
| $(0, 5)$ lamp hit | nothing | yes, by luck |
| $(1, 4)$ NEE | glass $\to$ lamp | no |
| $(2, 3)$ join | glass $\leftrightarrow$ glass | no |
| $(3, 2)$ join | glass $\leftrightarrow$ floor | no |
| $(4, 1)$ light tracing | floor $\to$ pinhole | yes |

### The views partition the image

Each path's MIS shares over the strategies that can make it sum to 1. A weighted view keeps one strategy's share of every
path, so adding every weighted view gives back the image exactly:

$$\sum_{s,t} \text{view}_{s,t} = \text{MIS image}.$$

An unweighted view (weight 1) is one strategy's own estimate of all the light of its path length that it can make,
unbiased but often noisy.

## Free or built?
- **Strategy views and StrategyGrid** are a debugging view, tier 4 machinery, creating no effect. They show what each $(s, t)$ split contributes.

## Decisions

**[Learn] NEE at the camera's first hit in the Cornell box is which $(s, t)$?** $(1, 2)$. The answer given was $(0, 2)$.
- *Why $(1, 2)$:* the lamp point was sampled from the light's distribution, so it's light side ($s = 1$). The pinhole and the
  wall are camera side ($t = 2$). The segment between them is the shadow ray.
- *$(0, 2)$ means no light-side vertex at all.* That's the camera seeing the lamp directly. The lamp hit on the wall's path
  would be $(0, 3)$.
- *$(2, 1)$* is light tracing.
- *$(1, 1)$* is the lamp splatted straight to the camera.

**[Learn] Which splits can make MirrorBox's caustic path?** The lamp hit and light tracing. The answer given was light tracing
only.
- *Why both:* every other split joins at a glass vertex, as in the table above.
- *Light tracing only* forgets the camera path that bounces into the lamp by luck. That's cp-58's speckled caustic, and
  the reason MIS left 0.062 noise there instead of light tracing's 0.027.
- *All five* ignores delta vertices.
- *NEE and light tracing* would need NEE through glass.

**[Learn] Add every weighted view: what do you get?** The MIS image. The answer given was twice the image.
- *Why the MIS image:* the shares per path sum to 1, so the views partition the image. Measured, it's equal to
  $2\times10^{-9}$.
- *Twice* is cp-58's Sum with weights 1 and 1.
- *Direct light only* forgets that joins and light tracing are views too.
- *Nothing meaningful*: the sum is exact.

**[Decide] How is the grid made?** A StrategyGrid component (recommended, chosen).
- It's reusable on any scene and renders in Play Mode like ContactSheet, sharing its tiling.
- *A live setting only* would mean tiling screenshots by hand.
- *An editor menu* shows nothing while it renders.

**Questions and notes during the round.**
- The learner asked that everything be documented well enough to explain it all at the presentation.
- Building ends with Dec 10, Dec 11 is presentation prep, and the presentation is on Saturday.
- Every proposal demo stays, and triangle meshes are in scope for more varied sample scenes, especially prismatic objects.

**Decisions made without asking, recorded for the video:**

- **The sky counts as a lamp hit**, $(0, d + 2)$, since only camera paths find it.
- **The view only works in MIS mode.** Other modes don't run every strategy, so `RenderParams` zeroes the view outside MIS
  and the setting is hidden there.
- **$t = 0$ means "show everything"**, since every real strategy has $t \ge 1$. That keeps the off state in the same
  constant.
- **The view rides on the existing weights**, so with the view off MIS is byte-identical to cp-60.
- **The grid's layout:** rows are path lengths (segments) and columns are $s$, with $s$ from 0 to the row's length. The empty
  cells above the diagonal stay black.
- **TileSheet extracted** rather than copied, so ContactSheet and StrategyGrid share one tiling and font. The learner's
  comments moved with the code, and the two helpers that had no doc block in the original still have none.

## Problems hit

None. The grid tool and the view worked on the first run.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console | clean |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| MIS with the view off | byte-identical to cp-60 |
| The 20 weighted views of MirrorBox up to 5 segments, summed, 64 samples | the MIS image to $2\times10^{-9}$; no value off by more than $10^{-5}$ (splat rounding) |
| ContactSheet on TileSheet | renders and labels as before |
| StrategyGrid, MirrorBox, 3 segments, 128 samples | weighted and unweighted grids saved (111 s each) |

Each strategy's share of MirrorBox's image (64 samples):

| Segments | Shares |
|---|---|
| 1 | $(0, 2)$ 0.0017, $(1, 1)$ 0.5098 |
| 2 | $(0, 3)$ 0.0236, $(1, 2)$ 0.0959, $(2, 1)$ 0.1511 |
| 3 | $(0, 4)$ 0.0006, $(1, 3)$ 0.0290, $(2, 2)$ 0.0168, $(3, 1)$ 0.0473 |
| 4 | $(0, 5)$ 0.0012, $(1, 4)$ 0.0375, $(2, 3)$ 0.0068, $(3, 2)$ 0.0068, $(4, 1)$ 0.0341 |
| 5 | $(0, 6)$ 0.0040, $(1, 5)$ 0.0124, $(2, 4)$ 0.0048, $(3, 3)$ 0.0025, $(4, 2)$ 0.0028, $(5, 1)$ 0.0112 |

- **The lamp seen directly is almost all light tracing:** $(1, 1)$ against $(0, 2)$, 99.7%. Light tracing spends every start
  point on the lamp, against one camera sample per lamp pixel (cp-59).
- **Direct light on the walls is split between light tracing and NEE.**
- **The mirror ball's reflection of the room** appears under $(1, 3)$, NEE after the mirror bounce. Light tracing can't
  reach it.

## Shots to capture

- [ ] `strategy-grid-weighted.png` with exposure raised: the tiles that add up to the image.
- [ ] `strategy-grid-unweighted.png`: each strategy alone, the lamp-hit column speckled.
- [ ] Live: Show One Strategy stepping through $(0, 3)$, $(1, 2)$, $(2, 1)$ on the walls.

## Explainers to build (Manim)

- The triangle grid filling in tile by tile, then all tiles sliding together into the final image.
- One path labeled with its vertices, the split point sliding along it, $(s, t)$ counting.
