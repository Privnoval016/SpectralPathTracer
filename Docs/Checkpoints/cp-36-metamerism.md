# cp-36-metamerism

Goal. Show metamerism, the reason a renderer needs spectra at all. Two surfaces with different reflectance spectra can
give exactly the same color under one light and different colors under another, and an RGB renderer, which only ever
had the color, can't tell them apart under any light.

Scene `Metamers.unity`: three panels in the ColorChecker's gray, light skin and blue sky. A digit on each is made of
the panel's metamer, so under D65 the panels look plain, and under F11 they read 334. Press L in Play Mode to switch
lamps, and turn on split screen to see the RGB half stay plain. The metamers are rebuilt from
`Data/Spectra/Metamers/Metamers.asset` with its Build Metamers button.

## What changed

1. `Metamers` (Editor) builds the metamer of a reflectance that looks most different under a lamp. It adds a
   metameric black, a spectrum D65 can't see at all, and searches for the one the lamp sees most.
2. `MetamerRecipe` is an asset holding a lamp, the original reflectances and a smoothing width. Its inspector's Build
   Metamers button writes `<recipe>.csv` beside it and imports the columns as `MeasuredSpectrum`s with the CSV
   importer, then lists each $\Delta E$.
3. `Data/Spectra/Metamers/` holds the recipe (F11; Neutral 6.5, Light Skin, Blue Sky), the CSV and the three
   metamers, and `Materials/Metamers/` a material for each.
4. `Metamers.unity` starts from the ColorChecker scene, with the same camera and nine-lamp switcher.

## Free or built?
- **Metamerism** is tier 2, free from spectral transport. We wrote no metamerism code in the renderer, and the mismatch under F11 falls out of the spectral products.
- **The metamer spectra** are authored data, not an effect. Building them from metameric blacks is Editor tooling, and the RGB half stays plain because RGB mode keeps only the D65 color.

## Decisions

**[Learn] How can two different spectra give exactly the same color under D65?** The eye keeps three numbers. Right.
A surface under a light reaches the eye as $\rho(\lambda) S(\lambda)$, and all the eye keeps of it are the three
integrals $X, Y, Z = \int \rho S \bar{\mathbf x}\, d\lambda$. A whole curve collapses to three numbers, so a large family
of curves lands on the same triple. Changing $S$ changes the weights inside the integrals, which is why the match is
only for one light. D65 not being flat doesn't matter, since even a flat light is integrated against three curves.
8-bit rounding isn't it, because metamers match in float XYZ. Scaled copies would differ in brightness, not match.

**[Learn] What does the RGB half show under F11?** The two paints stay identical. Right. RGB mode turns a measured
material into one albedo before rendering, its color under D65 (`MeasuredSpectrum.ReflectanceRgb`). Metamers have
the same D65 color by definition, so the RGB renderer gets two identical albedos and nothing downstream can separate
them. No rough version of the spectrum survives to give a smaller gap, and F11 in RGB is just its RGB color, so the
patches aren't black either.

**[Decide] Where do the metamers come from?** Built from metameric blacks. The D65 match is exact by construction,
the F11 gap can be made large, and the math is short enough to present. The measured chart against the photo chart
already matched under D65, but cp-35's renders showed their gap under F11 is small. Hand-tuned curves would only
match approximately and couldn't be rebuilt.

**[Decide] What does the scene show?** A hidden pattern, the digits 334 drawn in each panel's metamer. Under D65 there
is nothing to see, which makes the reveal under F11 and the blank RGB half the whole point of the shot. Pairs of
swatches side by side read more easily as numbers but less on screen, and adding them to the ColorChecker would have
broken one demo per scene.

**Why smooth the metamers by 20 nm?** Without smoothing, the best metamers have spikes exactly on F11's lines
($\Delta E$ about 64), which no paint has. A 20 nm blur leaves gentle waves and still gives $\Delta E$ 39 to 52; 30 nm
drops it to about 32.

**Why a recipe asset and a CSV?** The recipe records exactly how the metamers were made, the way every other
spectrum records its source, and the CSV can be read and diffed like the measured data. A one-off menu command would
have left nothing to show how they were built.

**Why is D65 the only reference light?** RGB mode bakes every measured material under D65, so a D65 match is exactly
what makes the RGB renderer blind.

**Why a 0.1 mm gap between digit and panel?** At 2 mm, the light above cast a thin shadow line under each bar that gave
the digits away under D65. The ray offset is about 2 $\mu$m here, so 0.1 mm is still safe, and its shadow is about 0.03
mm, far under a pixel.

**Why does `Metamers` have its own Lab conversion?** `SigmoidFit.Lab` is private, fixed to D65's white and carries a
derivative for the fit, and the metamers need Lab under the lamp's own white.

## The math

On the 5 nm grid from 380 to 780 nm, a reflectance $\rho$ has the color $A\rho$ under D65, with $A$ the $3 \times 81$
matrix whose columns are each sample's share of $D65\,\bar{\mathbf x}$ (split between neighbors the way the renderer
interpolates). A metameric black is any $b$ with $Ab = 0$, so $\rho + kb$ has exactly $\rho$'s color. Projecting any
$p$ onto that space gives one,

$$b = p - A^\top (AA^\top)^{-1} A\, p.$$

The candidates are $p = \tilde B^\top d$, the lamp's smoothed weights along a direction $d$, for 4096 directions
spread over the sphere. Each gets the largest $k$ with $0 \le \rho + kb \le 1$, and the one with the largest
$\Delta E_{76}$ under the lamp wins.

## Verification

| Check | Result |
|---|---|
| $\Delta E$ under D65, original against metamer | at most 0.0001 |
| $\Delta E$ under F11 | 52.2 (gray), 38.9 (skin), 45.6 (sky) |
| RGB-mode albedo, original against metamer | identical to 5 decimals |
| Spectral renders at 128 samples | D65 plain, incandescent barely visible, F11 bright, RGB LED faint, sodium as brightness only |
| D65 at 1080p and 256 samples | no digit and no edges visible |
| Split screen under F11 | the digits stop at the divider |
| Runtime code | unchanged |

## Problems hit and fixes

- The digits sat 2 mm in front of their panels, and their shadows drew thin lines under D65. The gap is now 0.1 mm.

## Shots to capture

- [ ] The three plain panels under D65, then the LightSwitcher stepping to F11 and 334 appearing.
- [ ] Split screen under F11, dragging the divider across the digits.
- [ ] The original and metamer spectra in the inspector, one over the other.

## Explainers to build (Manim)

- Two different curves, each multiplied by D65 and the three matching functions, landing on the same XYZ point.
- A metameric black: a wavy curve whose three D65-weighted areas are zero, added to a patch without moving its color.
- The same two curves under F11's three spikes, read at only three wavelengths and coming apart.
