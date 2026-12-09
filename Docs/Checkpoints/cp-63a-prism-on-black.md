# cp-63a-prism-on-black

Goal. The learner's album-cover idea: the classic optics composition of a white beam entering an apex-up prism on black
and a spectrum fanning out of the other face, with the beams made visible by haze. It's physically rendered from our own
scene, with a continuous spectrum, and no artwork or graphics copied. It became possible once light paths could scatter in
fog (cp-63), since only light paths reach the fan through the glass. The scene folder was also reorganized so the demos are
easy to find.

## What changed

1. **`Scenes/Demos/PrismOnBlack.unity`**, built from PrismFog:
   - the slit walls and the screen removed;
   - the sky set to black;
   - a haze slab of $\sigma_t = 1.5$ per meter, albedo 1 and $g = 0.2$, 3 m across and 0.2 m thick around the beams' plane;
   - the prism in a new flint glass, 10 cm on a side, at minimum deviation;
   - the beam starting off the left edge;
   - the camera straight above, looking down the prism's axis.
2. **`Materials/Glass/FlintF2`**: a flint glass by Abbe number, $n_d = 1.620$, $V_d = 36.37$, like Schott F2.
3. **No fog inside glass.** A new path flag, `PathFlags.InGlass`, flips whenever a bounce crosses a surface (`CrossSurface`).
   Free flight and absorption skip fog for segments inside glass (`SamplePathScatter`, `PathAbsorption`). This is the
   start of the roadmap's cp-67 (media inside objects).
4. **Scenes folder** reorganized through the AssetDatabase, so references, timelines and the build list follow:

   | Folder | Contents |
   |---|---|
   | `Demos/` | PrismBeam, TwoPrisms, PrismOnBlack, DiamondVsGlass and its turntable |
   | `Showcases/Color/` | ColorChecker, CornellBoxMeasured, Metamers, SodiumBox, FilterStack, BlackbodySweep |
   | `Showcases/Lights/` | CornellBox, ManyLights, SphereLamp, MirrorBox |
   | `Showcases/Glass/` | Prism, PrismScreen, BacklitPrism, Metals |
   | `Showcases/Fog/` | FogCornell, PrismFog |
   | `Furnaces/` | as before |

   `Scenes/README.md` indexes every scene with what it shows, its settings and its checkpoint.

**To film it:** Strategy MIS, Max Bounces 8, Gamut Mapping on, exposure +3. 2048 samples take about 200 s.

## The math

### Minimum deviation, and why flint

Through a prism of apex $A$, the beam bends least when it crosses symmetrically, parallel to the base inside. Then

$$n \sin\frac{A}{2} = \sin\frac{A + D}{2} \quad\Rightarrow\quad D = 2\arcsin\!\left(n \sin\frac{A}{2}\right) - A .$$

For $A = 60^\circ$:

| Glass | $n$ | $D$ |
|---|---|---|
| Crown | 1.52 | $39^\circ$ |
| Flint F2 | 1.62 | $48^\circ$ |
| N-SF11 | 1.78 | $66^\circ$ |

The classic image has a shallow V, so flint: the beam rises $24^\circ$ into the left face and the spectrum leaves the right
face falling about $24^\circ$, symmetric about the prism. The angle of incidence is then
$\arcsin(1.62 \sin 30^\circ) = 54.1^\circ$. Flint's dispersion ($V_d = 36$) is about half of SF11's, so the fan starts
narrow and widens as it travels.

### The layout

The camera turns $24^\circ$ about the vertical so the incoming beam (world $+x$) rises at $24^\circ$ in the image. The prism's
apex points along the image's up axis, $(\sin 24^\circ, 0, \cos 24^\circ)$, extruded along the vertical. Its origin is the
incenter, a third of the way up, so the prism sits 1.5 cm lower in the image and the beam crosses the faces near mid-height.

### Why the beams glow, and why only light paths draw the fan

A thin beam of irradiance $E$ seen from the side scatters toward the camera about $L \approx \sigma_s\, p(\theta)\, E\, \ell$,
with $\ell$ the length of beam the line of sight crosses. Looking down the prism's axis, $\ell$ is the beam sheet's 7.2 cm
height. Inside the fan, the light reached the haze through the prism's two delta faces. NEE can't aim through glass, so only
light paths that scatter in the haze (cp-63's fog light vertices) can draw it.

### No fog inside glass

Every glass boundary is a path vertex, so a path knows when it refracts in or out. Its in-glass flag flips on each
transmission, and fog is skipped while it's set. Shadow rays, camera connections and joins never pass through glass (it
blocks them), so they're always outside. Before this, the haze box also filled the prism. Fog inside the glass was lit only
by rare camera paths that refracted onto the beam, which showed as colored speckle inside the triangle even at 2048 samples.

### The faint white beams

They're the prism's Fresnel reflections, off the entry face and from inside the exit face. They don't disperse, so they're
white, and they stay in the shot because they're physically there.

## Free or built?
- **Spectrum fanning out of the prism on black** is tier 3 for the colors. The flint glass has $n(\lambda)$ and the rainbow follows.
- **Visible beams in haze** are tier 4. We built the fog volume and the InGlass flag, and light paths make the haze glow.

## Decisions

**[Decide] Which glass for the album look?** Flint, about $48^\circ$ (recommended, chosen).
- It gives the shallow V of the classic composition.
- *N-SF11* gives the widest spectrum but a steep $66^\circ$ V.
- *Crown* bends only $39^\circ$, and its thin fan overlaps its colors more.

**[Decide] How should the Scenes folder be organized?** Demos, showcases by topic, and furnaces (recommended, chosen).
- Demos come first and feature scenes are grouped by topic, with a README index.
- *Flat folders* put every feature scene in one list.
- *Numbered folders* sort in presentation order but read less clearly.

**Decisions made without asking, recorded for the video:**

- **A physical render, not a copy.** The composition (an apex-up prism, a beam in, a spectrum out, on black) is the classic
  optics demonstration. The spectrum is the real continuous one, with no flat bands or graphics from any artwork.
- **Looking down the prism's axis**, so it reads as a triangle and the beam sheet's height lies along the line of sight.
- **A thin haze slab**, which lights only the beams' plane and keeps the background black. $g = 0.2$ keeps the beams
  visible at 90 degrees.
- **Fog left out of glass in the renderer**, after two rotated haze boxes (one per prism face) left an unfogged wedge below
  the base. Boxes can't tile the space around a triangle, and the flag is exact and general.
- **Full frames for the comparison, not split screen.** The fan runs diagonally.

## Problems hit

- **Colored speckle inside the prism**, from haze inside the glass. Fixed by the in-glass flag.
- **The first layout** had the beam entering near the base corner, since the prism's origin is its incenter. Lowering the
  prism 1.5 cm in the image fixed it.
- **An eval found no prism** because the open scene had changed in the editor. Reopening PrismOnBlack (with no unsaved
  changes) fixed it.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console | clean |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| Light furnace | passes |
| MirrorBox BDPT (glass ball, no fog) | 2 pixels off by one 8-bit level, as in cp-63 |
| PrismOnBlack spectral, BDPT, 2048 samples, 8 bounces, exposure +3 (202 s) | the white beam entering the left face, the spectrum leaving the right face red to violet and widening, a clean black prism, faint white reflections |
| PrismOnBlack RGB, same (222 s) | the same beam, and one white beam where the spectrum is |

Stills: `Recordings/Stills/prism-on-black-spectral.png` and `prism-on-black-rgb.png`.

## Shots to capture

- [ ] The spectral and RGB stills side by side: a spectrum against one white beam.
- [ ] The prism turning slowly in movie mode, the spectrum sweeping as it leaves minimum deviation.
