# cp-60-bdpt-connections

Goal. Make Strategy MIS full bidirectional path tracing. Every camera vertex is joined to the light vertices its slot's
light path stored, and every way of splitting a path between a camera part and a light part becomes a traced strategy.
cp-59's MIS recursion was built for this. The only change to it is that a join at any vertex now counts.

## What changed

1. **`Join.compute`** (kernel `JoinVertices`) and **`JoinStage`**, run after each Intersect and before Shade in MIS mode.
   - Each queued camera vertex is rebuilt from its ray and hit, as Shade does, and its MIS numbers are carried across the
     hit locally.
   - It loops over the slot's stored light vertices with a shadow test each, and adds the MIS-weighted light to the path's
     radiance.
   - It has one UAV, so it stays clear of cp-59's Metal limit.
2. **`GpuLightVertex` grew from 80 to 112 B.** `Reserved` became `Lanes` (the light path's lane bits) and `Padding0`, and the
   light path's `MisVcm` and `MisVc` were added. ShadeLight now stores the vertex after the MIS hit update.
3. **The recursion counts every join.** `JoinedHere` is gone, and `MisBounce` adds $V_{cm}$ at every bounce.
4. **`JoinWeight`** in `Mis.hlsl`, the MIS weight of one join.
5. **`PathTracerShaders.Join`** and the wiring. `RecordLightPhase` returns the wave's light vertices for the joins.

## The math

### What a join adds

A camera vertex $y$ with throughput $\beta_c$ and a light vertex $x$ with arriving light $\beta_l$ add, if nothing blocks the
segment between them,

$$\beta_c\, f_y\, G(y, x)\, f_x\, \beta_l, \qquad G(y, x) = \frac{|\cos\theta_y|\,|\cos\theta_x|}{d^2} .$$

Each throughput carries the $G$s of its own sampled segments, in the form $f\cos/p$. The joining segment was sampled by
neither side, so its whole $G$ appears with nothing dividing it. $\cos\theta_y$ projects the light onto $y$'s surface, and
$\cos\theta_x/d^2$ is how big $x$'s patch looks from $y$. Both BSDFs are new, since each throughput stops at its vertex.

### Which joins

Lamp hits, NEE and light tracing reach paths of at most Max Bounces $+ 1$ scene vertices. A join of camera depth $d_c$ and
light depth $d_l$ makes $d_c + d_l + 2$, so

$$d_c + d_l \le \text{Max Bounces} - 1 .$$

At Max Bounces 4 that's 3 joins at the camera's first hit, 2 at its second and 1 at its third: 6 shadow tests per sample.
Every path up to the limit can then be made by every split, which is what the weights assume.

### The weight

$$w = \frac{1}{\underbrace{p^{cam}_A(x)\,(V^l_{cm} + V^l_c\,p^l_{rev})}_{\text{camera side reaching } x \text{ and past it}} + 1 + \underbrace{p^{l}_A(y)\,(V^c_{cm} + V^c_c\,p^c_{rev})}_{\text{light side reaching } y \text{ and past it}}}$$

- $p^{cam}_A(x)$ is $y$'s BSDF pdf toward $x$, per unit area at $x$: $p_\omega \cos\theta_x/d^2$.
- $p^l_A(y)$ is the same from $x$ toward $y$.
- The reverse pdfs are each vertex's pdf back along its own path.

### The recursion, every join counted

$$V_c \leftarrow \frac{\cos\theta_o}{p_\omega}\big(V_c\,p_{rev} + V_{cm}\big)$$

$V_{cm}$ is the ratio of the strategy that joins the path at this vertex. In cp-59 only first-vertex joins existed, so it
entered only there. Now every join is traced, so it enters at every bounce.

### Lanes

A path through dispersive glass keeps only its hero lane (cp-46), and Resolve averages over the camera path's lanes $C$. A
join carries only the lanes both paths still have, $C \cap L$, scaled by $|C|/|C \cap L|$. For a hero-only light path and a
full camera path that's 4.

## Free or built?
- **Joins between light and camera paths** are tier 4 machinery. They create no effect and let caustics, glass and fog light be found from both ends.

## Decisions

### Round 1

**[Learn] What light does a join add?** $\beta_c f_y G f_x \beta_l$. The answer given was $\beta_c f_y f_x \beta_l / d^2$.
- *Why the full $G$:* the joining segment was sampled by neither side, so both cosines appear.
- *$/d^2$ alone* is too bright at grazing angles. At $\cos = 0.3$ on both ends, it's about 11 times too bright.
- *Like NEE, $/pdf$:* neither end is sampled from the other. $x$'s pdf already sits inside $\beta_l$.
- *$\beta_c\beta_l$* misses both BSDFs, since each throughput stops at its vertex.

**[Learn] Which joins may we make?** Only $d_c + d_l \le 3$ (right). Longer joins would make paths that no other strategy
reaches, and their shares would be undercounted, as with cp-59's light-path depth.
- *All of them* adds paths of up to 10 vertices, each undercounted.
- *$d_l = 1$ only* discards valid strategies. NEE joins a fresh lamp point, not a stored vertex.
- *$d_c = d_l$* has no basis in the math.

**[Decide] How many light vertices does each camera vertex join?** Every allowed one (recommended, chosen).
- It's textbook BDPT, and the recursion only changes in one place.
- It costs at most 6 shadow tests per sample at Max Bounces 4.
- *One at random* (the roadmap's original "one-sample connection choice") would put the pick probability $1/k$ into every
  strategy's pdf, with $k$ the length of a light path that may not exist.
- *The last only* drops most strategies.
- **The roadmap's one-sample choice is replaced by this.**

**[Learn] Light path hero-only, camera path with four lanes?** Hero only, scaled by 4 (right). In general the scale is
$|C|/|C\cap L|$.
- *Adding all four* leaves the hero at a quarter.
- *Dropping the join* breaks the shares.
- *The camera's lanes* is the missing factor of 4.

### Round 2

**[Decide] Where do joins run?** In their own kernel before Shade (recommended, chosen).
- It's a small kernel with one UAV, like Shadow, and Shade is untouched.
- *Inside Shade* would grow it toward cp-59's silent-write limit.
- *After Shade, from a stored $y$* needs another big buffer.

**[Learn] Which MIS numbers does a light vertex store?** After the hit, before the bounce (right). A join replaces $x$'s
bounce, so it needs the numbers the camera connection at $x$ uses.
- *Starting values* ignore the vertices in between.
- *After the bounce* builds in a direction the join never takes.
- *None* can't work, since $x$'s position can't give back the subpath's pdfs.

**[Decide] Per lane or scalar in the vertex?** Per lane, 112 B (recommended, chosen).
- It matches the path state and cp-64.
- The vertex buffer grows from 126 to 176 MB at full waves.

**[Learn] With every join traced, what does `JoinedHere` return at a camera path's third vertex?** `MisVcm`. The answer given
was `MisVc`.
- *Why `MisVcm`:* $V_c$ already carries the strategies that split the path behind this vertex, through $V_c\,p_{rev}$.
  The new term is the strategy that splits it *at* this vertex, whose ratio $V_{cm}$ holds.
- *`MisVc`* counts the earlier strategies twice and leaves the new one out.
- *0* is cp-59's restriction, under which the joins' shares would sum past 1.
- *1* confuses pdf ratios with counts.

### Question during the round: what is MIS and how are we using it?

Each strategy alone is unbiased but good at different light: NEE on walls, light tracing on caustics, camera paths on
mirrors. MIS splits each path's light among the strategies that could have made it, in proportion to their pdfs, so the
shares sum to 1. A strategy's weighted sample is

$$w_s\,\frac{f}{p_s} = \frac{f}{\sum_t p_t},$$

so a lucky find with a tiny $p_s$ is divided by the sum of all pdfs instead, and the firefly disappears. We carry the other
strategies' pdfs as two running numbers per path and weight every place light is added: lamp hits, NEE, light tracing's
splats, and now joins.

### Decisions made without asking, recorded for the video

- **A new `Join.compute`** rather than a second kernel in Shade's or Connect's file. Its `_Depth` means the camera's depth,
  which in Connect's file means the light's, so a separate file avoids two meanings of one name.
- **The camera's MIS numbers carried across the hit inside the join**, on a local copy, since Shade's own update comes later
  in the loop.
- **Joins skipped at the last camera depth**, since $d_c = $ Max Bounces leaves no allowed light depth. The stage isn't
  recorded there.
- **Light vertices read through a read-only buffer**, since Metal reads float3 structs back empty from a writable one
  (cp-53).
- **Delta light vertices skipped** with the stored delta flag. Their BSDF is zero toward any join.

## Problems hit

None this time. The join kernel worked on its first run. ShadeLight's bigger vertex write kept the light furnace passing,
so cp-59's 6-UAV headroom held.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console | clean |
| Cornell spectral and RGB, ColorChecker, Path Tracing | byte-identical to cp-51 |
| Light furnace, 16 samples | passes, the same numbers as cp-52 |
| Light Tracing against cp-58 | unchanged since cp-59 |

BDPT (Strategy MIS) against the references, spectral, 4 bounces:

| Scene | Over | Result |
|---|---|---|
| MirrorBox, 1024 samples | Path Tracing | diffuse 1.0000, mirror and glass 0.9999, lamp 1.0000, caustic 0.997 (the reference's noise) |
| CornellBox, 512 | Path Tracing | 0.9999, blocks 0.9989 to 1.0006 |
| SphereLamp, 512 | Path Tracing | 1.0001, blocks 0.9987 to 1.0011 |
| BeamFloor, 256 | Path Tracing | 1.0000 |
| PrismBeam, 256 | Sum | 1.0000, every block |
| DiamondVsGlass, 512 (dispersive, tests the lane scale) | Path Tracing | 0.9995, blocks 0.9995 to 1.0010; r, g, b each within 0.01% |

MirrorBox noise at 64 samples, relative RMSE:

| Mode | Back wall | Plain floor | Caustic | Ceiling (bounce light only) |
|---|---|---|---|---|
| Path Tracing | 0.210 | 0.322 | 0.661 | 0.780 |
| Light Tracing | 0.082 | 0.080 | 0.027 | 0.112 |
| Average | 0.113 | 0.166 | 0.333 | 0.394 |
| MIS, cp-59 | 0.054 | 0.148 | 0.062 | 0.091 |
| **BDPT** | **0.052** | 0.148 | 0.062 | **0.077** |

- **Joins help light that has bounced.** On the ceiling, which only gets bounce light, they cut noise by 15% from cp-59, to
  a tenth of path tracing's.
- **Elsewhere they change little.** In MirrorBox direct light dominates everywhere else.
- **Time:** 1024 samples took 101 s by wall clock, about the same as cp-59.

## Shots to capture

- [ ] `strategies-bdpt-64.png`: the five modes, BDPT in the last tile.
- [ ] The ceiling at 64 samples, path tracing against BDPT, where bounce light shows the difference.

## Explainers to build (Manim)

- A camera subpath and a light subpath with dashed joins between every allowed pair, the long ones crossed out past the length
  limit.
- One path split every possible way (lamp hit, NEE, joins at each vertex, light tracing), each split's pdf a bar, the shares
  stacking to 1.
