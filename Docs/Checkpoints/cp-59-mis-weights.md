# cp-59-mis-weights

Goal. Combine camera paths, next-event estimation (NEE) and light tracing so each path's light is counted once, shared by
how likely each strategy was to find it. cp-58 showed what fixed weights do: Sum doubles, Average halves the mirror and keeps
half of path tracing's caustic speckle. Strategy MIS weights every contribution by the balance heuristic, path by path.

## What changed

1. **Strategy MIS**, a fifth value. Path Tracing, Light Tracing, Sum and Average are unchanged, and Path Tracing keeps cp-37's
   suppression, so its images are byte-identical.
2. **`Paths/Mis.hlsl`**: the running numbers each path carries (`StartCameraMis`, `StartLightMis`, `MisHit`,
   `MisFirstLightHit`, `MisBounce`) and the four weights (`LampHitWeight`, `NextEventWeight`, `CameraConnectionWeight`,
   `LampConnectionWeight`). The numbers live per lane in `GpuPathState.MisVcm` and `MisVc`, reserved since the start.
3. **Light pdf helpers** in `Lights.hlsl`: `LightPickPdf` (which `SelectLight` now uses), `LightStartPdf`,
   `LightEmissionPdf`, `NextEventPdfArea`, and `UsesSphereCone` and `SphereConePdf`, shared with NEE's own sampling.
   `LightEmission` gained the light's index, its pick pdf and its emission pdf, and `DrawLightEmission` draws a light path's
   start from its pixel and sample, the same every time.
4. **Camera pdfs**: `CameraDirectionPdf` ($1/(A\cos^3\theta)$) in `Camera.hlsl` and `CameraPdfArea` in `CameraConnection.hlsl`.
5. **`_Mis`** in the frame constants (byte 256, the buffer now 272 bytes).
6. **Light paths stop at Max Bounces in MIS mode**, and the inspector hides Max Light Vertices there.
7. **Metal workaround**: ShadeLight went from 8 UAVs to 6. The unused vertex counts became end markers in the vertex runs,
   and the per-depth light sums moved to a second kernel, `SumLightVertices`, with its own `LightSumsStage`.

## The math

### The balance heuristic

A path $\bar x$ that several strategies $s$ can make gets, from the strategy that made it,

$$w_s(\bar x) = \frac{p_s(\bar x)}{\sum_t p_t(\bar x)} ,$$

where every $p_t$ is the density strategy $t$ would have had of making exactly these vertices. The shares sum to 1 path by
path, so the image is unbiased, and each path leans on the strategy most likely to find it. A strategy that can't make the
path has $p_t = 0$ and takes nothing: on the mirror ball, camera paths get weight 1.

The three strategies here, for a path from a lamp vertex $x_0$ to the camera:

| Strategy | Builds | Exists when |
|---|---|---|
| Lamp hit | every vertex from the camera, the last one by a bounce that hits the lamp | the lamp has a surface (not a beam) |
| NEE | every vertex from the camera except the lamp point, picked by NEE | the vertex before the lamp isn't delta |
| Light tracing | every vertex from the lamp, the last joined to the pinhole | the vertex the camera sees isn't delta |

### Pdfs as ratios, carried as the path grows

Comparing strategies needs ratios such as $p_{LT}/p_{cam}$, which multiply one factor per vertex:

$$\frac{p_{LT}}{p_{cam}} = \frac{p_{start}(x_0)}{p_{\to}(x_0)} \prod_i \frac{p_{\leftarrow}(x_i)}{p_{\to}(x_i)} .$$

Here $p_{\to}$ is a vertex's area pdf from the camera's side and $p_{\leftarrow}$ its area pdf from the light's side. The light
side's pdf of $y_{j-1}$ needs $y_j$'s BSDF evaluated with the light arriving from $y_{j+1}$, so it's known only after the
bounce at $y_j$. That's why the product grows one vertex behind, and why two running numbers suffice. This is the recursion of
Georgiev's "Implementing Vertex Connection and Merging", with merging left out:

- **Start, camera:** $V_{cm} = 1/p_{img}(\omega)$, $V_c = 0$.
- **Start, light:** $V_{cm} = 1/p_{emit}$, $V_c = \cos\theta_0 / p_{emit}$ (0 for a beam). Here $p_{emit} = p_{start} \cdot \cos\theta_0/\pi$
  with $p_{start} = P_{pick}/\text{Area}$, or $p_{start}$ alone for a beam.
- **Every hit:** $V_{cm} \mathrel{*}= d^2$ (skipped on a beam's first segment, whose light doesn't spread), then both
  $\mathrel{/}= |\cos\theta|$ at the new vertex.
- **A light path's first hit:** also $V_{cm} \mathrel{*}= P_{pick}\, p_{NEE,A}(x_0)$, NEE's area pdf of the lamp point
  seen from this hit.
- **Every bounce:** $V_c \leftarrow \frac{\cos\theta_o}{p_\omega}\,\big(V_c\, p_{rev} + J\big)$, $V_{cm} \leftarrow 1/p_\omega$,
  where $J$ is $V_{cm}$ at the first vertex and 0 after it.
- **A delta bounce:** $V_c \mathrel{*}= \cos\theta_o$, $V_{cm} = 0$, since nothing can join the path at a delta vertex.

$V_{cm}$ holds the strategy that would join the path at its newest vertex. $V_c$ holds every strategy that splits it further
back. The full recursion adds $V_{cm}$ at every bounce, one term per vertex connection. We only trace joins at a path's first
vertex: light tracing meets a camera path at the camera's first hit, and NEE meets a light path at its first hit. So
`JoinedHere` adds $V_{cm}$ only there. cp-60's general connections delete that one condition.

### The weights

$$w_{hit} = \frac{1}{1 + P_{pick}\,p_{NEE,A}\,V_{cm} + p_{emit}\,V_c} \qquad (\text{a camera path seen directly: } \tfrac{1}{1 + p_{start} V_{cm}})$$

$$w_{NEE} = \frac{1}{\frac{p_{bsdf}}{p_{light}} + 1 + \frac{p_{emit}\cos\theta_s}{p_{light}\cos\theta_\ell}\,(J + V_c\,p_{rev})} \qquad (\text{no first term for a beam})$$

$$w_{LT} = \frac{1}{1 + p_{cam,A}\,(J + V_c\,p_{rev})}, \qquad w_{lamp} = \frac{1}{1 + p_{cam,A}/p_{start}}$$

### The camera's pdf over the whole image

Camera paths aim one sample into each of $N$ pixels. Light tracing traces $N$ light paths that land anywhere. With equal
counts the fair camera pdf is the image-wide one. A pixel covers $A/N$ of the plane at $z = 1$ and $d\omega = \cos^3\theta\,dA$,
so

$$p_{img}(\omega) = \frac{1}{A\cos^3\theta} = W_e \cos\theta .$$

As an area pdf at a vertex, $p_{cam,A} = p_{img}\,|\cos\theta_v|/d^2$. At 960 by 540, $N = 518{,}400$, the factor a per-pixel
pdf would be off by.

## Free or built?
- **Caustics and lamp light found with less noise** is tier 4. MIS makes no new effect. It weights each strategy by how well it finds a path, so the caustic from tier 1 stops being speckle.

## Decisions

### Round 1

**[Learn] With the balance heuristic, what weight does a camera path get for a MirrorBox caustic it happens to find?**
Nearly 0. The answer given was about 1/2.
- *Why nearly 0:* the camera path's bounce off the floor has to land in the narrow cone the glass ball refracts onto the
  lamp. A light path through the ball lands in the caustic by construction, since the ball focuses it there. So
  $p_{light} \gg p_{cam}$, and light paths carry the caustic, with 24x less noise in cp-58.
- *About 1/2* is cp-58's Average, which kept half of path tracing's speckle (0.333) and halved the mirror.
- *Nearly 1* rewards a low pdf, which is exactly the firefly.
- *Brightness* breaks the per-path sum to 1.

**[Learn] To weight a camera path's lamp hit, which pdfs does it need?** Every strategy's, for this exact path (right). They
are computed from the camera path's own positions, normals and BSDFs.
- *Only its own* can't compare.
- *The same slot's light path* is an unrelated path.
- *The image's average pdf* breaks the per-path sum.

**[Learn] When can a camera path at $y_j$ compute the light side's pdf of $y_{j-1}$?** After sampling $y_j$'s bounce (right).
The light side's choice at $y_j$ depends on where the light arrived from, the camera path's next direction. Lambert happens
not to depend on it, but mirrors, glass and later lobes do.
- *At $y_{j-1}$*, $y_j$ isn't known yet.
- *Only at the lamp* would mean storing every vertex.
- *Never*: the camera path has every position, normal and BSDF the light side would use.

**[Decide] Where does MIS apply?** A fifth Strategy (recommended, chosen).
- It keeps every Path Tracing baseline and cp-58's modes for the before picture.
- *MIS everywhere* changes every path-traced image for little gain with Lambert and delta materials.
- *Replacing Sum and Average* loses the before picture.

### Round 2

**[Learn] MIS with Max Bounces 4 and Max Light Vertices 6: what goes wrong?** Long paths come out too dark. The answer given
was too bright.
- *Why too dark:* a 6-vertex path only light paths make still gives camera paths and NEE a share, from pdfs computed from
  its geometry, and they never add it. Shares that should sum to 1 sum to about $\tfrac12$ on the walls.
- *The fix:* light paths stop at Max Bounces in MIS mode.
- *Too bright* can't happen, since MIS never gives a path more than one share.
- *Nothing* is wrong because weights know pdfs, not depth limits.
- *Wasted work* is wrong because those weights aren't 0.

**[Learn] Camera $\to$ mirror $\to$ back wall, NEE there: light tracing's term in NEE's weight?** 0. The answer given was
larger.
- *Why 0:* light tracing would have to join the mirror point to the pinhole, and a delta BSDF is zero toward it. In the
  recursion the delta bounce zeroes $V_{cm}$, which carried that term.
- *Larger (focusing)*: focus isn't the issue, the impossible join is.
- *The same as without the mirror* is cp-58's half-bright reflection again.
- *Half* doesn't describe a mirror.

**[Learn] The camera's first-vertex pdf must be taken...** over the whole image. The answer given was per steradian, no image
term.
- *Why the whole image:* $N$ light paths compete with $N$ camera paths, one per pixel, so the per-pixel pdf $N/(A\cos^3\theta)$
  divided by $N$ is the fair one.
- *Per steradian, no image term* leaves an arbitrary scale on the split.
- *Per pixel* is $N$ times too big, so camera paths would win nearly everything.
- *It cancels* holds inside one estimator (cp-53), but not between two.

**[Decide] Per lane or one scalar?** Per lane, float4 (recommended, chosen).
- All four lanes hold equal numbers today, at the same GPU speed.
- cp-64's fog, with distance pdfs that differ by wavelength, then only adds its pdfs.

### Round 3

**[Learn] The camera sees the lamp directly. Which other strategy can make that path?** Light tracing's lamp vertex. The
answer given was NEE from the camera.
- *Why light tracing's lamp vertex:* the pinhole has no BSDF, so there's no camera NEE. "Pick a lamp point and see which
  pixel it lands in" is GenerateLight's lamp splat (cp-53).
- *How it splits:* light tracing spends all $518{,}400$ start points on the lamp, against one camera sample per pixel it
  covers (about 1,700 pixels), so the lamp's own image comes almost entirely from splats.
- *None* would count the lamp twice.

**[Learn] Camera NEE toward a beam: the lamp-hit strategy's term?** 0. The answer given was the same as for a lamp.
- *Why 0:* a beam has no surface and one exact direction, so no bounce can ever find it. A positive share would darken the
  beam light.
- *The aperture's area* appears in light tracing's term, not the hit term.
- *Very large*: weights never see brightness.

**[Learn] A camera path hits SphereLamp after a floor bounce: NEE's pdf of that point?** NEE's cone pdf as area. The answer
given was their average.
- *Why the cone pdf:* the denominator must hold the density of what NEE actually does from the floor point, a uniform
  direction in the sphere's cone:
  $P_{pick} \cdot \frac{1}{2\pi(1-\cos\theta_{max})} \cdot \frac{\cos\theta_\ell}{d^2}$.
  That is about $P_{pick}\cos\theta_\ell/(\pi r^2)$ for a far sphere, 4 times the uniform $P_{pick}/(4\pi r^2)$ at the cap's
  center and 0 on the far side.
- *The average* is a procedure no strategy runs.
- *The start pdf* belongs to light tracing's term.
- *None*: NEE does sample spheres.

**[Decide] Which heuristic?** Balance (recommended, chosen).
- It's what was taught, and Veach showed nothing beats it by much.
- `Mis()` keeps power one line away.

### Decisions made without asking, recorded for the video

- **The VCM recursion with joins only at the first vertex**, rather than three hand-built products. It's the standard,
  checked form, and cp-60's general connections become one deleted condition plus the connections themselves.
- **The lamp point drawn again at the light path's first hit.** NEE's pdf of a sphere's lamp point depends on the shaded
  point, which isn't known at the start. Drawing the same random numbers again gives back the light, the point and its
  normal without storing anything.
- **Emitters outside the light table get weight 1**, since only camera paths find them.
- **Weights skip the sky**, which only camera paths reach.
- **The MIS numbers update only in MIS mode**, behind `_Mis`, so the other modes are untouched.
- **Max Light Vertices hidden in MIS mode**, since MIS overrides it.
- **Roulette is left out of the pdfs.** Every strategy uses the same roulette-free pdfs for the same path, so the shares
  still sum to 1.
- **The vertex counts became end markers.** `_LightVertexCounts` was written and never read. A run now ends at the first depth
  its path never reached, written as depth 0 when the path misses or stops. A reader stops there, so a vertex from an
  earlier wave never counts.
- **The light sums in their own kernel**, `SumLightVertices` in ShadeLight's file with its own stage, run once per wave. It walks
  each run until the marker, so the light furnace now checks the markers too.

## Problems hit

- **ShadeLight silently wrote nothing.** With the MIS code in, Light Tracing showed only the lamp, and the light furnace read
  0 at every depth past the start. Disabling pieces one at a time found it:
  - ShadeLight at its 8-UAV limit failed as soon as any MIS line was added, even one guarded off by `_Mis`.
  - At 7 UAVs, the hit bookkeeping alone worked but the full code didn't.
  - At 6 UAVs the full code works.

  The same family as cp-53's Metal bugs: as the kernel grows, the Metal compiler needs more room, and past a limit every
  write is dropped with no error. The fix removed two UAVs (the end markers and the sums kernel above).
- **cp-58's back wall numbers were wrong.** Its box, counting the dumped rows from the bottom, also covered the tops of both
  balls (10,473 delta pixels). The cp-58 devlog now has the corrected table.
- **Two shader warnings** ("potentially uninitialized") from early returns in `NextEventPdfArea` and `LampHitWeight`. Both now
  have a single return.

## Verification

| Check | Result |
|---|---|
| Compile, 13 kernel files, console | clean |
| Cornell spectral and RGB, ColorChecker, Path Tracing | byte-identical to cp-51 |
| Light furnace, 16 samples | passes at every depth, the same numbers as cp-52 (0.000% to 0.365%) |
| Light Tracing and Sum against cp-58 | image mean equal to $10^{-8}$; 358 pixels a few fixed-point steps apart (6 visible, by one 8-bit level), from float rounding in the recompiled light kernels flipping a stochastic rounding step |

MIS against the references, spectral, 4 bounces:

| Scene | MIS over | Result |
|---|---|---|
| MirrorBox, 1024 samples | Path Tracing | diffuse 1.0000, mirror and glass 1.0000, lamp 1.0000, caustic 0.997 (the reference's noise) |
| CornellBox, 512 | Path Tracing | 0.9999, blocks 0.9990 to 1.0004 |
| SphereLamp, 512 | Path Tracing | 1.0001, blocks 0.9989 to 1.0008 |
| BeamFloor, 256 | Path Tracing | 1.0000 |
| PrismBeam, 256 | Sum (exact there, cp-56) | 1.0000, every block |

MirrorBox noise at 64 samples, relative RMSE against each mode's own 1024-sample render:

| Mode | Back wall | Plain floor | Caustic | Mirror and glass |
|---|---|---|---|---|
| Path Tracing | 0.210 | 0.322 | 0.661 | 0.482 |
| Light Tracing | 0.082 | 0.080 | 0.027 | (black) |
| Sum, Average | 0.113 | 0.166 | 0.333 | 0.482 |
| **MIS** | **0.054** | 0.148 | 0.062 | 0.482 |

- **On the back wall MIS beats both strategies.** Each path goes to whichever finds it better.
- **On the caustic it's 5.4x cleaner than Average**, but about 2.3x light tracing's noise. The balance heuristic still gives
  camera paths a small share there.
- **On the plain floor it lands between the two.** The balance heuristic is close to the best single strategy, not always
  better than it.
- **On the mirror and glass it matches path tracing**, at full brightness.
- **1024 samples take 106 s**, against 96 to 102 s for the other modes, measured by wall clock through the editor.

## Shots to capture

- [ ] `average-vs-mis-64.png`: Average's speckled walls and caustic beside MIS.
- [ ] `strategies-mis-64.png` and `strategies-mis-1024.png`: all five modes.
- [ ] Live on MirrorBox: the Strategy dropdown from Sum to Average to MIS.

## Explainers to build (Manim)

- Strategies voting: one path drawn three ways (lamp hit, NEE, light tracing), each with a bar for its pdf, normalized into
  shares that stack to 1.
- The recursion: a camera path growing vertex by vertex, $V_{cm}$ and $V_c$ updating, the reverse pdf arriving one vertex
  late.
- The mirror zeroing $V_{cm}$: the join line from the mirror to the pinhole crossed out.
