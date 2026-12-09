# cp-74-grating

Goal. Diffraction gratings, and a CD as the first one in a scene. Fine parallel grooves scatter light that interferes, so
each wavelength leaves in a few sharp directions, called orders. This merges the roadmap's cp-74 (the grating) and cp-75
(the CD). It sets up demo #4, a beam projected through a grating onto a wall.

## What changed

1. **`MaterialType.Grating`** (5), a new delta material.
2. **`GratingSurface`**, with these fields:
   - `GrooveSpacing` (1600 nm, a CD's track pitch);
   - `Circular` (grooves circling the object's origin, or straight and crossed along its local x axis);
   - `FirstOrder` (0.2 per side) and `SecondOrder` (0.05 per side).

   Order 0 gets what's left (0.5 by default). The shares are scaled down if both sides of both orders would add up to more
   than all the light.
3. **`SurfaceHit.Across`** is the direction across the grooves at the hit, in the surface's plane. `GrooveAcross` in
   `Trace.hlsl` computes it, and only for gratings.
4. **`SampleBsdf` gained an `across` parameter.** `Shade` and `ShadeLight` pass `surface.Across`.
5. **`Bsdf.hlsl`** gained `PickOrder`, which picks an order by its share, and `SampleGrating`, which turns the light into
   that order.
6. **`Materials/Waves/CompactDisc`** (aluminum-like, albedo 0.9) and **`Meshes/CompactDisc.asset`**, a flat ring 12 cm across
   with a 15 mm hole, 128 segments.
7. **`Scenes/Showcases/Waves/CompactDisc.unity`**:
   - the disc tilted 20 degrees toward the camera;
   - the six small studio lamps plus one placed near its mirror direction;
   - a faint sky so the disc itself shows.

## Free or built?

- **Diffraction orders** are tier 4. Rays only reflect and refract, so the grating equation was written into a custom BSDF.
- **The continuous rainbow streaks** come from spectral transport once that BSDF exists. Each wavelength is sent to its own
  angle. RGB can only send its three channel wavelengths, so it draws three separate dots per lamp.

## The math

### The grating equation

Light leaving neighboring grooves adds up only where the next groove's wave is a whole number of wavelengths behind:

$$d(\sin\theta_m - \sin\theta_i) = m\lambda$$

A longer wavelength needs a bigger angle, so red is deflected most. That is the reverse of a prism, where blue bends most
because glass's index is higher for blue.

### In 3D

Light can arrive at any angle to the grooves, not just in the plane across them. Split the incoming direction $\omega_i$ into
its part in the surface, $t_i = \omega_i - n(\omega_i \cdot n)$, and its part along the normal. Order $m$:

1. keeps $t_i$'s travel along the grooves;
2. shifts its travel across them: $t_m = t_i + \frac{m\lambda}{d}\hat g$;
3. leaves with $\omega_m = t_m + n\sqrt{1 - |t_m|^2}$.

If $|t_m| \ge 1$, the order would have to leave below grazing, so it doesn't exist at that wavelength. Order 0 is the mirror
direction.

For a 1 $\mu$m grating and head-on light, the first orders of RGB's three wavelengths leave at 27.7, 33.3 and 37.7 degrees.
Spectral fills everything from 22 to 51 degrees. A CD (1.6 $\mu$m) spreads its first order over 13.7 to 29.2 degrees.

### Sampling

- **The order** is picked with its share, so its weight (share over chance) is 1, times the material's tint.
- **Spectral:** an order other than 0 sends each wavelength a different way. Only the hero wavelength continues, the same
  rule as dispersive glass.
- **RGB:** an order other than 0 picks one of the three channels at random. It sends that channel at its wavelength (612,
  549 or 465 nm) and weights it by 3 to make up for the other two. Order 0 keeps all lanes in both modes.

### Grooves

- **Straight grooves** are crossed along the object's local $x$ axis, so they run across it within the surface.
- **Circular grooves** circle the object's origin, so they're crossed heading away from it.

Both directions are taken to world space with the inverse of the object's matrix (built from its rows' cross products) and
projected into the surface. That's why a CD's rainbows run radially through its center.

## Decisions

**[Learn] Which color does a grating deflect most in the first order?** Red (right). The angle grows with
$\lambda$, the reverse of a prism.
- *Blue, like the prism* mixes up the mechanisms. Prisms sort by index, gratings by wavelength.
- *All the same* would make no rainbow.
- *Green* has no basis.

**[Learn] What does RGB show in a grating's first order?** Three separate spots (right answer). The learner picked "one white
spot".
- **Three spots:** RGB has to plug in a wavelength per channel, and each lands at its own angle.
- *One white spot* is RGB's prism, where one index $n_d$ bends all channels together. A grating's whole effect depends on
  $\lambda$, so it can't collapse that way.
- *A smooth rainbow*: three directions can't fill a continuum.
- *Nothing*: RGB can render orders, at three wavelengths only.

**[Decide] How bright should each order be?** Per-order weights (recommended, chosen). They're tunable, conserve energy, and
mirror how real gratings are blazed.
- *Scalar diffraction* (sinc-squared from the groove shape) is more physical but harder to tune.
- *Equal shares* make order 0 too dim.

**[Decide] How to split toward demo #4?** Grating and CD now, the projection demo next (recommended, chosen).

### Decisions made without asking

- **The 3D grating equation, not the in-plane one.** Light hits a CD's curved grooves at every angle, and the in-plane formula
  would be wrong almost everywhere.
- **Missing orders absorb their light.** Real gratings send it into the remaining orders. That would need per-wavelength
  renormalization, and the loss only happens near grazing.
- **RGB picks one channel per order** with the bounce sample's second number, which order 0 and other materials don't use.
- **The groove direction is computed only for gratings**, so every other material's hit is unchanged (baselines
  byte-identical).
- **Grooves cover the whole ring**, though a real CD's data runs only from 23 to 58 mm. The inner clear plastic isn't modeled.
- **A generated ring mesh, not Unity's cylinder.** The cylinder's 20-sided rim showed facets, and it had no hole.
- **Albedo 0.9**, about aluminum's reflectance.
- **Lighting:** the bubble scene's two softboxes were turned off. A grating facing a large even light just reflects it, and
  the disc read as uniform gray. Small lamps make the streaks. One lamp near the mirror direction shows the disc's own
  reflection beside them, and a faint sky (0.06 zenith) keeps the disc visible.

## Problems hit

- **The disc rendered as uniform gray, even as a mirror.** Its material reference was lost because the material asset and the
  scene were created in the same Editor call, so the disc fell back to the default matte. Fixed by assigning the material from
  the saved asset.
- **The first lighting** (the bubble's two softboxes) washed the disc out to a uniform reflection, as above.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console after a rendered frame | clean |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| Order directions, Python twin of the shader, head-on, 1 $\mu$m | 27.71, 33.30 and 37.73 degrees at 465, 549 and 612 nm, equal to $\arcsin(\lambda/d)$ |
| Oblique, 30 degrees in-plane, $m = -1$ | $\sin\theta$ out $-0.0500$, as the grating equation gives |
| Conical, light with a component along the grooves | kept exactly (0.4000), and the direction stays unit length |
| CompactDisc spectral and RGB, MIS, 1024 samples, 1920 by 1080 | 95 s each: continuous streaks against separate red, green and blue dots |

Stills: `Recordings/Stills/compact-disc-spectral.png` and `compact-disc-rgb.png`.

There's no furnace check. A white grating in a white furnace loses the light of orders that can't exist, by design.

## Shots to capture

- [ ] The CD turning slowly under the lamps, its streaks sweeping.
- [ ] Split screen: continuous streaks against RGB's dots.
- [ ] A lamp moving across the disc, its order-0 image and rainbow moving together.

## Explainers to build (Manim)

- Waves from neighboring grooves, in step only at the angles where the delay is a whole number of wavelengths.
- The same picture for red and blue, red's angle larger, beside a prism's reversed order.
- The 3D version: the arrow along the grooves kept, the arrow across them stepped by $m\lambda/d$.
