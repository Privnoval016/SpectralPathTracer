# cp-50-prism-noisy

Goal. The textbook prism experiment, honestly: a small lamp behind a slit, an SF11 prism, and a white screen where
the spectrum lands. The rainbow on the screen is light that came through glass and then bounced off a diffuse
surface, a caustic, and a path tracer that starts at the camera can barely find it. This is Ch6's cliffhanger and the
reason for Ch7.

Scene `PrismScreen.unity`: a 1 cm by 10 cm lamp (emission 400) behind a 3 mm slit in a black wall, an equilateral
N-SF11 prism at minimum deviation for all colors, and a white screen 0.6 m along the green ray, seen from the side.
The sky is a 2% gray so the setup is visible.

## What changed

No renderer code. The scene is built by a script that places everything by tracing the beam with the same vector
Snell's law the renderer uses.

## The math

### Why a caustic is hard from the camera

A camera ray hits the screen, which is diffuse. Two ways to find the lamp's light there:

1. **NEE.** The shadow ray toward the lamp hits the prism and is blocked. It can't be let through: the light reaching
   this point came along a bent path, and a straight line through the glass is a path light never takes. Letting it
   through, scaled by a transmittance, would paint unbent, undispersed light in the wrong place, which is biased.
   Finding the bent path means solving for it (manifold next-event estimation).
2. **A random bounce.** The cosine-sampled direction has to enter the prism, refract twice, a delta each time, and leave
   aimed exactly at the 1 cm lamp 0.6 m away, behind a 3 mm slit. The chance is roughly the lamp's solid angle seen
   through the prism and the slit, far smaller than cp-37's 1.4%.

So almost every path finds nothing, and the few that hit carry enormous weight: speckle.

### How noise scales with the lamp

The hit chance $p$ scales with the lamp's area. The relative noise of a hit-or-miss estimate is about $1/\sqrt{p}$
per sample, so halving the lamp's radius divides $p$ by 4 and needs 4 times the samples for the same noise. A smaller
lamp gives a sharper spectrum and a noisier render. Noise falls only as $1/\sqrt N$: 8192 samples are about 11 times
cleaner than 64, at 128 times the cost.

### The setup

At minimum deviation an equilateral prism's deviation is $\delta = 2\arcsin(n\sin 30^\circ) - 60^\circ$, about
$68^\circ$ for SF11's $n = 1.79$ at 550 nm. The colors fan by about 8.6 degrees between 430 and 680 nm, roughly 9 cm on
the screen.

## Free or built?
- **The spectrum on the screen** exists in tier 3 and tier 1 physics. Dispersion splits the colors and the lit screen is a caustic. Path tracing barely finds it, so it only becomes visible with tier 4 light tracing (cp-53) and beams (cp-54).
- **The white stripe beside it** is tier 1. It is Fresnel reflection off the prism's first face, and reflection does not disperse.

## Decisions

**[Learn] Why is the rainbow on the screen so hard to find?** Only a lucky bounce finds it. Right. The glass doesn't
absorb much (SF11 transmits about 92% per face), the lamp is bright, and a prism refracts rather than scatters.

**[Learn] Halve the lamp's radius. How many more samples for the same noise?** About 4 times. Right. Twice would ignore
that the hit chance falls with area, the same count ignores the lamp getting harder to hit, and 16 times squares the
effect twice.

**[Learn] Why can't the shadow ray pass through the glass?** A straight line isn't a path light takes through glass. The
answer given was that the transmittance is unknown, but Fresnel gives it exactly for any ray. The problem is geometry:
the one path that bends onto the lamp has to be solved for, and a straight one would put unbent, undispersed light in
the wrong place. Speed and "glass isn't a light" are beside the point.

**[Decide] How is the experiment built?** A lamp behind a slit, Newton's layout, light leaving in a thin sheet. A sphere
lamp without a slit lights the prism from a wide cone so the colors smear, and cp-54's collimated beams don't exist yet.

**Decisions made without asking, recorded for the video:**

- **Placement by tracing the beam.** The script turns the prism about its vertical axis in 0.25 degree steps and keeps
  the least deviation at 550 nm. Its first version did this for green alone, and at that turn blue (450 nm) left the
  prism through a different face beyond the critical angle, total internal reflection, so the reported spread was 0. It
  now keeps only turns where 430, 550 and 680 nm all leave through the same face. The beam enters through the prism's
  center, which also moved the best turn.
- **A 2% gray sky.** In a fully dark room the first 64-sample render was black except for a few colored speckles, and the
  screen, wall and prism were invisible. A dim sky shows the setup without competing with the spectrum.
- **Lamp strength 400.** Bright enough that the few paths that find it are clearly colored, since the spectrum's
  brightness on the screen is what the noise is measured against.
- **The first long render was lost.** Its captures omitted the camera source and didn't save, and the wait stopped at
  6540 samples. The second run fixed both.
- **Sample counts.** 64, 1024 and 8192. 16,384 was planned, but at about 10 samples a second it would take half an hour
  for a point the 8192 render already makes.

## Verification

| Check | Result |
|---|---|
| Placement by tracing | least deviation 69.0 degrees at 550 nm, blue to red spread 8.6 degrees, about 9 cm on the screen |
| 64 samples (10 s) | a black screen with a handful of colored speckles |
| 1024 samples (110 s) | sparse speckle, a hint of red on one side and blue on the other |
| 8192 samples (791 s) | a rainbow you can read, red to violet across the screen, still made of speckle |
| A white speckled stripe beside the rainbow | uncolored, so most likely the beam's Fresnel reflection off the prism's first face, since reflection doesn't disperse |
| Console | empty |

After 13 minutes of rendering, the spectrum is visible but nowhere near clean. Noise falls as $1/\sqrt N$, so a clean
image would take hundreds of thousands of samples, and a smaller lamp or narrower slit would make it worse. Tracing from
the light instead (Ch7) sends every beam through the slit and prism by construction.

## Shots to capture

- [ ] The screen at 64, 1024 and 8192 samples, side by side: speckle, sparse speckle, a noisy rainbow.
- [ ] The path inspector on the screen inside the fan: almost every path wanders off, and the rare winner threads the
  prism to the lamp.

## Explainers to build (Manim)

- A screen point firing random bounces, nearly all missing the prism and the slit, one threading through.
- The same scene traced from the lamp: every beam goes through the slit, splits in the prism and lands on the screen,
  the setup for Ch7.
