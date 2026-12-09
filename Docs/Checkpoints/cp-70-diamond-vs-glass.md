# cp-70-diamond-vs-glass

This checkpoint merges the roadmap's cp-68 (studio lighting), cp-69 (gem generator) and cp-70 (diamond vs glass). It was done
early, ahead of cp-57 to cp-67, to land proposal demo #2 before the deadline. Nothing in Ch7 or Ch8 is cut. Gems need neither:
camera paths refract through delta glass straight into small lamps.

Goal. Proposal demo #2: a round brilliant diamond beside the same cut in crown glass, under studio lights. The diamond is
bright and throws colored fire, and the glass is dull and see-through. A dispersion slider sweeps the fire.

Scene `DiamondVsGlass.unity`:
- two 10 cm gems, diamond left and crown glass right, rotated 11.25 degrees;
- six small lamps (1 cm radius, strength 4) in a ring 60 cm out and 45 to 55 cm up;
- a dim 80 cm softbox overhead (0.5), a near-black floor and a black sky;
- the camera looking down at about 37 degrees.

**To film it:** Max Bounces 64, Gamut Mapping on, exposure +1. Sweep the diamond material's `AbbeIndex.Vd` in movie mode.

## What changed

1. **`TracedGem`**: a round brilliant as a convex solid, 73 planes from Tolkowsky's proportions (table ratio, crown angle,
   pavilion angle and girdle thickness in the inspector). No renderer change, since cp-42's convex shapes take any set of planes.
2. **Materials** in `Materials/Gems/`: `Diamond` (glass with `AbbeIndex` $n_d = 2.4175$, $V_d = 55.3$), `CrownGlass` (1.5168,
   64.17), `StudioLamp`, `Softbox` and `StudioFloor`.
3. **`MaxBounceLimit` raised from 16 to 64.** It only sized the live path stats (now 65 depths) and the path inspector's vertex
   records (`ProbeSizes.Vertices`, now 65).

## The math

### The cut as planes

Each facet ring is $N$ planes at evenly spaced azimuths $\phi$, each tilted $\alpha$ from the girdle plane and passing through
one point $p$ at its azimuth:

$$n = (\sin\alpha\cos\phi,\ \pm\cos\alpha,\ \sin\alpha\sin\phi), \qquad h = n \cdot p .$$

| Ring | Count | Tilt | Through |
|---|---|---|---|
| Table | 1 | 0 | height $g + (R - r_t)\tan 34.5^\circ$ |
| Bezel | 8 | $34.5^\circ$ | the girdle's top edge |
| Star | 8, between bezels | $21^\circ$ | the table's edge |
| Upper girdle | 16 | $42^\circ$ | the girdle's top edge |
| Girdle | 16 | $90^\circ$ | radius $R$ |
| Pavilion main | 8 | $40.75^\circ$ | the girdle's bottom edge |
| Lower girdle | 16 | $42^\circ$ | the girdle's bottom edge |

By construction the bezels meet the table at its radius $r_t = 0.53R$, and the crown is $(R - r_t)\tan 34.5^\circ = 0.323R$, or
16.2% of the diameter, tall. The pavilion mains meet at the culet $R\tan 40.75^\circ = 0.861R$, 43.1% of the diameter, below
the girdle. These are Tolkowsky's ideal proportions.

### Brilliance: the critical angle

Light leaves a medium of index $n$ only below $\theta_c = \arcsin(1/n)$: $24.4^\circ$ for diamond and $41.1^\circ$ for crown glass. A
brilliant's pavilion facets sit past diamond's critical angle, so light entering the crown reflects totally inside and comes
back out through the crown toward the viewer. Glass lets it leak out through the pavilion. Measured over each stone, the
diamond returns 4.4 times the glass's light.

### Fire: small lights in the dark

Dispersion sends each wavelength out in a slightly different direction. Under small lamps on black, an eye ray finds a lamp in
only some wavelengths, so the pixel flashes a color. Under a uniform sky every direction holds every wavelength, and the pixel
adds back up to white.

### Deep paths

Light trapped by total internal reflection keeps bouncing, so a bounce cap loses energy. In the gem furnace (a diamond gem in
a uniform white sky, which must read 1), the error halves each time the cap doubles: 2.3% at 8 bounces, 1.3% at 16, 0.6% at
32 and 0.17% at 64. Roulette doesn't end these paths early, since lossless glass keeps their throughput at 1.

## Free or built?
- **Brilliance** (diamond brighter than glass) is tier 1. A high index gives a small critical angle, so light bounces inside the stone many times.
- **Colored fire** is tier 3. We gave the diamond $n(\lambda)$ from an Abbe number and the fire falls out.
- **Gem shape** is tier 4 machinery, a convex solid from 73 planes. It creates no effect itself.

## Decisions

**[Learn] Light inside diamond and inside glass at 30 degrees?** Diamond reflects it all and glass lets it out. Right. 30 degrees
is past diamond's critical angle and below glass's. A higher index makes leaving harder, not easier, and below the critical
angle light does leave.

**[Learn] Why more fire under small lights in a dark studio?** Each eye ray sees one lamp in only some wavelengths. The answer
given was contrast. But the rendered pixels are physically colored or white before anyone looks: under an overcast sky they
come out white. A dimmer sky is darker white, and a flatter lamp spectrum doesn't create direction differences.

**[Decide] The cut?** A real round brilliant (recommended): 73 planes at Tolkowsky's proportions. A 25-plane cut reads as a bead
and an octahedron as a rough crystal.

**[Decide] The comparison?** Two gems side by side plus a slider (recommended). Swapping one gem's material loses the side by
side, and RGB against spectral isn't the proposal's comparison.

**Decisions made without asking, recorded for the video:**

- **The merge and the reorder.** cp-68 to cp-70 became one checkpoint done before cp-57, as the learner asked ("make sure we
  still do everything planned, just reordering"). The tag is `cp-70-diamond-vs-glass`. Ch7 and Ch8 follow in order.
- **`AbbeIndex` for the diamond**, not cp-48's Sellmeier preset. $V_d$ is one number to sweep for the slider, and an Abbe fit of
  diamond matches the catalog's $n_d$ and $V_d$ exactly, at the cost of the Sellmeier curve's shape far from the d line.
- **Facet angles not in Tolkowsky's set** (star $21^\circ$, upper and lower girdle $42^\circ$) are constants chosen to give
  well-shaped facets. Only the table, crown, pavilion and girdle are inspector fields.
- **The gems turn 11.25 degrees** so a main facet doesn't face the camera head-on.
- **Lamp strength 4, after 20.** At 20, every fire flash clipped to white, since a single wavelength's light was far over 1.
  At 4 the colors survive.
- **A near-black floor** (0.08 albedo, about 0.007 linear). The gems' caustics on the floor are found by camera paths only by
  luck, and light paths can't be added here: the lamps also light the floor directly, which both estimators would count
  (until MIS). The dark floor keeps that speckle out of the shot.
- **`MaxBounceLimit` 64**, after the furnace showed the 16 cap losing 1.3%. The comment "room for 16 + 1 depths" in
  `LivePathStats` now reads "room for every bounce plus the camera ray's hit".

## Problems hit

- **The first framing put the stones too close and the lamps too bright.** The fire clipped. The lamps went from 20 to 4, the
  camera moved back, and the floor went darker.
- **A false regression.** After the gem renders, the spectral Cornell and ColorChecker images differed from cp-51 in about 2,000
  pixels. Gamut mapping had been left on by the gem renders, and the render script's setup didn't reset the cp-55 display
  settings. With the setup fixed, everything is byte-identical.

## Verification

| Check | Result |
|---|---|
| Compile, console | clean |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| Diamond gem in a uniform white sky, 64 bounces | mean 0.9993, 0.9983, 0.9983 (off by 0.17%) |
| The same at 8, 16 and 32 bounces | off by 2.3%, 1.3% and 0.6%: truncation |
| Crown glass gem in the furnace, 16 bounces | off by 0.28% |
| DiamondVsGlass, spectral, 512 samples, 64 bounces (51 s) | diamond: the brilliant's arrows and colored fire around the crown; glass: dull and gray |
| Mean luminance over each stone | diamond 0.0202, glass 0.0046, a ratio of 4.4 |
| Diamond at $V_d = 15$ against 55.3 | many more and stronger colored flashes; the glass unchanged |

## Shots to capture

- [ ] Diamond beside glass, the camera orbiting slowly.
- [ ] A $V_d$ sweep from 55 to 15 in movie mode, the fire growing.
- [ ] The facets appearing ring by ring (table, bezels, stars, girdle facets, pavilion).

## Explainers to build (Manim)

- A ray inside a brilliant reflecting off the pavilion past the critical angle and leaving through the crown, against the same
  ray leaking out of glass.
- Three wavelengths leaving a facet in fanned directions, only one landing on a small lamp.
