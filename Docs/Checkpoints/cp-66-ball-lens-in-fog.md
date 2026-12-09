# cp-66-ball-lens-in-fog

Goal. Show chromatic aberration: a glass ball focusing a white beam, its converging and diverging cones made visible by haze,
red and blue focusing at different depths. It's a scene built entirely from existing features (dispersive glass, beams, fog
light vertices, BDPT). No renderer code changed.

Scene `Scenes/Showcases/Fog/BallLensFog.unity`, built from PrismOnBlack:
- the prism replaced by a glass sphere of radius 10 cm in flint F2 ($n_d = 1.620$, $V_d = 36.37$);
- a square 5 cm white beam from the left, through the sphere's center;
- the haze slab at $\sigma_t = 3$ per meter, albedo 1, $g = 0.2$, on black;
- the camera straight above, zoomed on the region behind the sphere (field of view 25 degrees).

**To film it:** Strategy MIS, Max Bounces 8, Gamut Mapping on, exposure +1.

## The math

### A ball lens

Light near the axis entering a glass sphere of radius $R$ comes to a focus at the effective focal length, measured from the
center:

$$f = \frac{nR}{2(n-1)} .$$

For flint at $n = 1.62$ and $R = 10$ cm, $f = 13.1$ cm, so the focus is about 3 cm behind the back surface.

### Chromatic aberration

The index depends on wavelength, so each wavelength has its own focus:

$$\frac{df}{dn} = -\frac{R}{2(n-1)^2} .$$

Between the F and C lines, flint's $\Delta n = (n_d - 1)/V_d \approx 0.017$, so the blue focus sits about 2.2 mm nearer the
ball than the red one. That's small, but it's enough to color the cone's edges:

- **Before the focus**, red converges the slowest, so its cone is outermost: orange-red edges.
- **After the focus**, blue, which crossed first, spreads the fastest and is outermost: blue edges.

The colors swap sides at the focus. Achromatic lenses pair a crown and a flint element so their $df/dn$ cancel.

### Why only light paths draw the cones

The light in the haze behind the ball reached it through the glass. NEE can't aim through glass, so the cones come from light
paths scattering in the haze (cp-63's fog light vertices) and joining the camera, as in PrismOnBlack.

### RGB

RGB glass has one index for all three channels, so every channel focuses at the same point. The cone is white, with no fringes
and no swap.

## Free or built?
- **Chromatic aberration of the ball lens** is tier 3. The flint glass has $n(\lambda)$, so each color focuses at its own depth with no new code.
- **Visible cones of light** are tier 4. The haze volume and BDPT only make the converging beam findable.

## Decisions

**Questions during the checkpoint:**
- The learner asked what the demo picture shows. The answer, recorded here: the setup, the ball as a lens, the focus, the
  colored edges as chromatic aberration swapping at the focus, and why RGB can't show it.

**Decisions made without asking, recorded for the video:**

- **Flint, not N-SF11.** SF11's $n = 1.785$ gives $f = 11.4$ cm, only 1.4 cm behind the back surface, and the beam's outer
  rays focus shorter still, so the focus landed on the glass. The converging cone was invisible and the diverging one flooded
  the frame. Flint moves the focus 3 cm out and
  keeps enough dispersion to color the edges. Crown would barely color them.
- **A 5 cm beam through a 20 cm ball**, narrow enough that spherical aberration (the edges of a ball lens focus shorter than
  its center) doesn't smear the focus.
- **Thicker haze** ($\sigma_t = 3$ against PrismOnBlack's 1.5), since the region of interest is only a few centimeters long.
- **A top-down view** like PrismOnBlack, so the cone's width lies across the image.
- **Exposure +1**, against PrismOnBlack's +3, since the focused cone is concentrated and bright.

## Problems hit

- **N-SF11 focused on the back surface** (first render). Switching to flint fixed it.

## Verification

| Render | Result |
|---|---|
| Spectral, BDPT, 1024 samples, 8 bounces, exposure +1 (119 s) | the converging cone with orange-red edges, the focus, the diverging cone with blue edges |
| RGB, same settings (103 s) | a white cone through the same focus, no fringes |
| Console | clean |

Stills: `Recordings/Stills/ball-lens-fog-spectral.png` and `ball-lens-fog-rgb.png`.

## Shots to capture

- [ ] Spectral above RGB: the fringes against the plain white cone.
- [ ] A slow push in along the axis through the focus, the edge color flipping.

## Explainers to build (Manim)

- Rays through a sphere, red and blue drawn separately, their two foci a few millimeters apart and the cone edges swapping.
- An achromatic doublet cancelling the shift.
