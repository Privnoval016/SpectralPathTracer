# cp-35-measured-lamps

Goal. Light scenes with real lamps instead of only daylight, blackbodies and line lamps. The CIE tabulates the
spectra of twelve fluorescent lamps (F1 to F12) and nine LEDs, the illuminants every color-science text uses, and a
light switcher steps one emitter through a list of them at the same brightness so only the shape of the light changes.

Scene `ColorChecker.unity`, whose light now carries a `LightSwitcher` with nine lamps. Press L in Play Mode to step
through them (the name shows in the corner), or animate its Index in a Timeline.

## What changed

1. `Data/Spectra/Lamps/` holds `FSeries.csv` (F1 to F12) and `Led.csv` (B1 to B5, BH1, RGB1, V1, V2), 380 to 780 nm
   every 5 nm, imported into 21 `MeasuredSpectrum` assets with the existing CSV importer. The sources table in
   `Data/Spectra/README.md` records where they came from.
2. `Emitter.SetLight` switches an emitter's kind and source in one call and leaves Strength alone, so every lamp keeps
   luminance $Y$ = Strength.
3. `LightSwitcher` (Tools) holds a list of `LampPreset`s, each a name, a kind and that kind's color, spectrum, lines or
   temperature, and an Index. L moves to the next lamp in Play Mode, Timeline can animate the Index, and `OnValidate`
   applies edits in Edit Mode.
4. The ColorChecker's light switches between D65, a 2700 K incandescent, F2 (cool white), F7 (broadband), F11
   (tri-band), LED-B3 (phosphor white), LED-RGB1 (three LED chips), sodium and mercury.

## Free or built?
- **Odd colors under fluorescent and LED lamps (F11)** are tier 2, free from spectral transport. We loaded measured lamp spectra, and the strange surface colors fall out of the products with three narrow bands.

## Decisions

**[Learn] Why does F11 look white but light surfaces strangely?** Its light is in three bands. Right. F11 puts nearly
all its power in narrow bands near 435, 545 and 610 nm, chosen to excite the three cones, so the eye adds them up to
white. A surface is then seen only at those three wavelengths, and whatever it does between the bands no longer counts.
Two paints that differ between the bands match under F11 and part under daylight, or the other way round, which is
cp-36. It isn't a matter of brightness (every lamp here has the same luminance) or of the lamp's color temperature,
which F11 shares with ordinary 4000 K lamps.

**[Decide] Which measured lamps?** All of CIE F1 to F12 and the CIE LED set. They are standard tabulated data with a
clear license, and between them they cover broadband, tri-band, phosphor-white and RGB LEDs. Datasheet curves from
manufacturers would have been traced from plots with unclear terms, and a handful of lamps would have left out the
broadband against tri-band comparison.

**[Decide] How does the light switch?** A component with presets that drives the scene's existing Emitter. One key
works live for the presentation, Timeline can animate the Index for footage, and the renderer needs no change since an
emitter's values already trigger a rebuild. Separate lamps toggled on and off would each need their own placement and
size, and a renderer-wide light override would bypass the scene.

**[Decide] Which scene shows it?** The ColorChecker. The 24 patches show a light's effect on many colors at once, and
cp-36 builds its metamers on the same chart.

**Why does every preset keep one luminance?** Every emitter kind is already normalized to $Y$ = Strength (cp-29 and
cp-31), so a switch changes only the spectrum and never the exposure. Anything that changes on screen comes from the
light's shape.

**Why does `SetLight` take every source at once?** A preset fully describes a light, so the emitter gets all of it in
one call and a stale spectrum or temperature can't survive from the previous lamp.

## The math

A patch with reflectance $\rho$ under a lamp $S$ scaled to luminance $Y_0$ gives

$$\mathrm{XYZ} = \frac{Y_0}{\int S\,\bar y\,d\lambda}\int \rho(\lambda)\,S(\lambda)\,\bar{\mathbf x}(\lambda)\,d\lambda.$$

When $S$ is three narrow bands at $\lambda_1, \lambda_2, \lambda_3$ with powers $s_k$, the integral collapses to
$\sum_k s_k\,\rho(\lambda_k)\,\bar{\mathbf x}(\lambda_k)$, so only three samples of $\rho$ decide the color.

## Verification

| Check | Result |
|---|---|
| All nine presets resolved through `MaterialTable`, Strength 3 | $Y$ = 2.997 to 2.998 |
| Lamps 0, 1, 4, 6 and 7 set through the switcher's Index and rendered at 64 samples | the expected kind and asset each time |
| Scene saved with the switcher on Index 0 | the light unchanged from cp-34 |

## Problems hit and fixes

- The render loop's variable `i` collided with the one inside the sample-wait helper, since shell functions share
  variables, so the first pass rendered the wrong lamps. Renamed and rerun.

## Shots to capture

- [ ] The ColorChecker stepping through all nine lamps with the label on.
- [ ] F2 against F11, both near 4000 K and both white, with the chart changing.

## Explainers to build (Manim)

- F7's smooth spectrum and F11's three spikes over the cone curves, both integrating to white.
- A patch's reflectance curve with three vertical lines at F11's bands, everything between them fading out.
