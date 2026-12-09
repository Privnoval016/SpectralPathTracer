# cp-57-two-prisms

Goal. Newton's recombination. A second prism, turned the other way and set against the first, gathers the rainbow back into a
white beam. Light paths carry one wavelength each past the first dispersive face, so the white is assembled on the screen
from many single-color paths landing in the same place.

Scene `TwoPrisms.unity`, built from `PrismBeam`:
- a second prism, the first one reflected through its exit face's middle (a half turn about the vertical axis there), with a
  1 mm air gap;
- both prisms in crown glass;
- the beam moved 12 mm sideways so every color clears the second prism's edge;
- the screen moved onto the outgoing beam.

No renderer code changed.

**To film it:** Light Paths and Gamut Mapping on.

## The math

### The pair is a slab

Reversed and face to face, two identical prisms make a rhombus: a slab with parallel outer faces and a thin gap inside. A slab
returns every ray parallel to how it came in, shifted sideways by an amount that depends on the index. Every wavelength leaves
along the original direction, so deviation and dispersion both cancel. A trace confirms it: every wavelength from 380 to 700 nm
leaves heading exactly $(1, 0, 0)$.

### White from single-color paths

Past the first dispersive face each light path keeps only its hero wavelength (cp-46). Lanes that ended never come back, and
they don't need to. Each path lands on the screen at the same spot, whatever its color, so the spot's sum over paths, through
`SampleColor`, is the beam's spectrum, white. The edges show faint fringes, since the slab shifts each wavelength by a slightly
different amount.

### Why crown glass

In N-SF11 the recombined stripe came out yellow, with r:g:b $= 1.21 : 1.11 : 0.69$. Two things removed blue.
- **Fresnel.** SF11's high index makes rays leave each face about 63 degrees from its normal, where roughly 20% reflects per
  face. Blue leaves even steeper and loses more, across four faces.
- **Violet misses.** Violet, which fans out farthest, passes the second prism's edge: 380 and 400 nm missed it.

In crown glass ($n_d = 1.517$) the angles are gentler, every wavelength passes, and the stripe is white,
$1.004 : 1.001 : 0.995$, with nearly twice the light. Newton's glass was crown-like.

## Free or built?
- **Colors recombining into white** are tier 1 geometry plus tier 2 transport. Two reversed prisms form a slab, so deviation and dispersion cancel. The white is the sum of single-color paths in one spot, which needs no effect code.
- **The yellow stripe in N-SF11** is tier 1. Fresnel losses at steep exit angles and the violet missing the second prism remove blue. Nothing special was built.

## Decisions

**[Learn] How does a second prism put white back together?** Many one-color paths land in one place. The answer given was that
the paths' lanes recombine. But ended lanes are zeroed for good (`KeepHeroOnly`), and they don't need to come back: the color is
in the sum over paths, not in any one path. The display doesn't blend anything, since the pixels are physically white where the
colors meet. And "it can't" is the same mistake as the lanes answer.

**[Learn] What leaves two identical prisms, the second reversed?** A parallel white beam, shifted sideways. The answer given was a
wider rainbow, which happens only with both prisms pointing the same way. Reversed, the deviations cancel along with the
dispersions, and the parallel gap faces rule out total reflection.

**[Decide] How is the second prism placed?** Traced, close behind (recommended), over a prism far behind at the rainbow (partial
recombination) or adding the same-orientation variant.

**Decisions made without asking, recorded for the video:**

- **The exit face, found by tracing.** The first script picked the face leaning toward the old screen, which was the wrong face,
  and the second prism caught nothing. A green ray traced with the renderer's slab test and vector Snell's law showed the beam
  leaves through the face with normal $(1, 0, 0.05)$.
- **The beam moved 12 mm sideways.** At minimum deviation the ray leaves 24 mm from the exit face's center, right at its 25 mm
  edge, and at 72 degrees to the face, so it crossed the gap past the second prism's edge. Offsets from 4 to 20 mm all pass.
  12 mm keeps blue's wider fan clear of the edges.
- **A 1 mm gap**, down from 5 mm, so less of the fan slides sideways before entering the second prism.
- **Crown glass for both prisms**, after the SF11 measurement above. The single-prism hero shot keeps SF11 for its wide rainbow.

## Verification

| Check | Result |
|---|---|
| Trace, crown glass, 380 to 700 nm | every wavelength through both prisms, leaving along $(1, 0, 0)$ |
| Light traced, 256 samples (22 s), crown glass | a white stripe on the screen |
| Stripe color summed, crown glass | r:g:b $= 1.004 : 1.001 : 0.995$ |
| The same in N-SF11 | $1.21 : 1.11 : 0.69$, yellow; about half the light |
| Renderer code | unchanged |

## Shots to capture

- [ ] The pair and the white stripe, then the second prism removed: the rainbow returns.
- [ ] SF11 against crown: the yellowed stripe next to the white one.

## Explainers to build (Manim)

- Two prisms forming a slab, colors fanning in the gap and leaving parallel and white.
