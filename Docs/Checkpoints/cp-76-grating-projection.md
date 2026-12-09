# cp-76-grating-projection

Goal. Proposal demo #4: a white beam hits a diffraction grating, and its orders are projected onto a wall as a white line
and rainbows. The RGB half shows what three wavelengths can do: three colored lines per order. It's the grating's version of
the prism demo (#1), and it uses cp-74's grating with no renderer changes.

## What changed

1. **`Materials/Waves/ReflectionGrating`**: a `GratingSurface` with straight grooves 1.6 $\mu$m apart, shares of 0.2 per first
   order and 0.05 per second order, and albedo 0.9.
2. **`Scenes/Demos/GratingProjection.unity`**, built from PrismBeam:
   - the same beam emitter (a 7 cm tall slit beam heading along $+x$);
   - a 5 by 10 cm grating quad at the origin, facing the beam head-on, its grooves vertical so the spectra spread
     sideways;
   - PrismBeam's screen turned into a 2.4 by 0.4 m wall, 0.5 m behind the beam, facing the grating;
   - the camera beside the grating looking back at the wall (field of view 50 degrees).

## Free or built?

- **The orders on the wall** are tier 4 twice over. The grating BSDF (cp-74) makes them, and light tracing (Ch7) is the only
  strategy that can carry a collimated beam through a delta surface onto the wall.
- **The continuous rainbows** are free from spectral transport once those exist. RGB's three lines per order are what a
  three-wavelength renderer can do.

## The math

### Where the orders land

The beam arrives head-on ($\theta_i = 0$), so $\sin\theta_m = m\lambda/d$. A wall $D = 0.5$ m back puts each wavelength at
$z = D\tan\theta_m$:

| Order | Violet (380 nm) | Red (780 nm) | On the wall |
|---|---|---|---|
| 0 | 0 deg | 0 deg | a white line at the center |
| $\pm1$ | 13.7 deg | 29.2 deg | 0.12 to 0.28 m out |
| $\pm2$ | 28.4 deg | 77.2 deg | 0.27 m to past the wall's edge |

The second order's violet edge (28.4 degrees) starts just inside the first order's red edge (29.2 degrees). The orders
overlap slightly, which is why spectroscopes use order-sorting filters. The second order is also about twice as wide and
carries a quarter of the light, so it's much dimmer.

### Why only light tracing sees it

The beam's light travels in a single direction, and each grating order is a single direction too. A camera path that hits
the wall and bounces toward the grating has zero chance of continuing exactly into the beam. NEE can't aim through a delta
surface. A light path starts in the beam, picks an order at the grating, lands on the matte wall, and connects to the camera.
Under MIS that path is the only strategy for this light, so it gets the full weight. Prism demo #1 works the same way.

## Decisions

**[Learn] Which strategy puts the spectra on the wall?** Light tracing (right).
- *Path tracing*: a camera path can't line up with a collimated beam through a delta bounce.
- *NEE*: shadow rays can't aim through a delta surface.
- *Any of them, just slower*: the other strategies have zero chance here, not just more noise.

**[Learn] What does the second order look like?** Wider, farther out and dimmer (right). Angles scale with $m\lambda/d$, and
the second order has a quarter of the first's light over about twice the spread.
- *The same, just dimmer*: its width doubles.
- *Reversed colors*: every positive order runs violet nearest the center to red farthest out.
- *White*: colors only mix where orders overlap, at the edges here.

**[Decide] What groove spacing?** 1.6 $\mu$m, like the CD (recommended, chosen). Two full orders per side with a slight
overlap, and the same pitch as the CD shot.
- *1 $\mu$m*: a wider first order, but only the violet-to-blue end of the second order exists.
- *600 nm*: first orders only, one big rainbow per side.

### Decisions made without asking

- **A reflection grating facing the beam head-on.** It reuses cp-74's material with no new code (a transmission grating would
  need one). Head-on incidence makes the layout symmetric and the angles the textbook $\arcsin(m\lambda/d)$.
- **The wall behind the beam.** Order 0 goes straight back, so the wall has to face the grating. The beam emitter is a light,
  not geometry, so it doesn't block anything.
- **Grooves vertical**, so the spectra spread horizontally across the wide frame, while the slit beam's 7 cm height gives each
  line some height.
- **PrismBeam's look kept**: the same gray room, exposure +3 and gamut mapping, so demos #1 and #4 read as a pair.
- **The slit walls and prism removed.** The grating needs no aperture, since the beam is already a slit.

## Problems hit

- **The first still renders stalled at 256 samples.** The loop split its arguments with `set -- $v`, which zsh doesn't word-split,
  so the settings pin failed and the old 256 target stayed. The renderer was fine. Rerun with explicit arguments.

## Verification

| Check | Result |
|---|---|
| GratingProjection spectral, MIS, 256 samples, 960 by 540 | 24 s. White order 0, first orders 0.12 to 0.28 m out with violet inside, wide dim second orders beyond |
| Stills, MIS, 1024 samples, 1920 by 1080 | spectral 98 s, RGB 99 s, split 106 s |
| RGB lines against the grating equation, $z = 0.5\tan(\arcsin(m\lambda/1600))$ | the six lines' pixel offset over $z$: 1336, 1339, 1343 (first order) and 1345, 1341, 1342 px/m (second), constant to 0.5%. A pinhole at 0.85 m gives about 1362 px/m, and the camera's 8 degree tilt explains the rest. |
| Console after the renders | clean |

Stills: `Recordings/Stills/grating-projection-spectral.png`, `grating-projection-rgb.png` and `grating-projection-split.png`.

## Shots to capture

- [ ] The split screen: rainbows against RGB's three lines per order.
- [ ] The grating turning slowly, the orders sweeping across the wall and order 0 moving at twice the turn.
- [ ] Groove spacing swept from 1.6 $\mu$m down to 600 nm, the second order sliding off the wall.

## Explainers to build (Manim)

- The beam, the grating and the wall from above, with each order's fan of wavelengths drawn to scale.
- The first- and second-order fans overlapping at 28.4 to 29.2 degrees.
