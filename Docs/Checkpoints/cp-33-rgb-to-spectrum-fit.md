# cp-33-rgb-to-spectrum-fit

Goal. Show why the renderer turns RGB colors into spectra with Jakob and Hanika's sigmoid fit by putting it next to the
two classic alternatives. Smits (1999) adds up seven basis spectra, and box spectra hold one flat block per channel.
All three give nearly the right color under white light, and they come apart under any light that isn't white.

Scene `ColorChecker.unity`, whose textured chart goes through the chosen method while the measured chart keeps its
measured spectra. Upsampling sits under Stratify Wavelengths in `Settings/PathTracerSettings.asset`, visible while a
spectral image is drawn. For the sodium comparison, switch the scene's light Emitter to the Lines kind with `Sodium`.

## What changed

1. An `Upsampling` setting (Sigmoid, Smits, Box) picks how every RGB color becomes a spectrum in spectral mode. Picker
   albedos, textures, color lights and the sky all go through one shader function, `UpsampledSpectrum`, which reads
   the linear RGB the GPU already has, so nothing new is baked.
2. `SmitsSpectra` holds Smits' seven reflectance bases from pbrt-v3, and Generate Smits Shader Table writes them into
   `SmitsTables.hlsl`, the same single-source pattern as the CIE tables.
3. Box spectra put blue below 490 nm, green to 580 and red above, clamped at 0.
4. The setting is part of `RenderParams`, so a change restarts, and fills a new row of `FrameConstants` (256 bytes).

## Free or built?
- **Different colors from different RGB to spectrum methods under sodium** are tier 2, free from spectral transport. The three methods are only different data, and they disagree under a non white light because many spectra share one RGB color, which is metamerism.

## Decisions

**[Learn] Why do the three methods give the chart different colors under sodium?** Only one wavelength survives.
Right. Under D65 a patch's color is $\int \rho\, D65\, \bar{\mathbf x}\, d\lambda$, and each method builds its $\rho$ to
give that integral, which many different curves can. Sodium exists only near 589 nm, so the color becomes
$\rho(589)$ times sodium's own fixed color, and nothing makes the curves agree at one point. The red patch reflects
0.119 there by the sigmoid, 0.270 by Smits and 0.430 by box spectra, against 0.101 measured. Sodium's brightness scales
every method equally, its color is computed once for all of them, and "they don't differ" is exactly the assumption
RGB rendering makes; it is metamerism, cp-36.

**[Decide] Which alternatives?** Smits and box spectra: Smits is the historical method a renderer would have used
before 2019, and box spectra are the simplest one to explain.

**[Decide] How is the method chosen?** A global setting, so one switch changes every RGB-derived spectrum in the scene
(albedos, textures, color lights, the sky). A per-material choice would have left lights and the sky on the sigmoid.

**[Decide] The observer swap (camera or bee matching functions)?** Deferred to the Deferred list; the upsampling
comparison came first.

**Why are Smits and box computed on the GPU from RGB?** Both are simple functions of the linear color, which the GPU
already holds for every material, texel, light and sky color. Only the sigmoid needs fitted coefficients, and those
were already there.

**Why do lights use the reflectance basis times D65?** It keeps a white light D65 under every method, the same rule the
sigmoid path follows, so only the shapes differ between methods and never the white point. pbrt's separate
illuminant tables would have changed the white too.

**Why clamp box spectra at 0?** (found while measuring) The cyan patch lies outside sRGB, so its red channel is
negative, and a box spectrum copied it into a negative reflectance. No surface reflects negative light; Smits already
clamps.

## The math

Smits' spectrum for a color whose smallest channel is red, with green below blue:

$$\rho(\lambda) = 0.94\,\big[r\,W(\lambda) + (g - r)\,C(\lambda) + (b - g)\,B(\lambda)\big],$$

with $W, C, B$ the white, cyan and blue bases, and the other five orderings built the same way from magenta, yellow,
red and green. A box spectrum is $\rho(\lambda) = \max(0, b)$ below 490 nm, $\max(0, g)$ to 580 nm and $\max(0, r)$
above.

## Verification

| Check | Result |
|---|---|
| Sigmoid (default) against cp-32: Cornell RGB, spectral, split, measured box | byte-identical |
| The same, ColorChecker scene | 2 of 518,400 pixels differ (float rounding from the restructured texture code) |
| $\Delta E_{76}$ under D65 over the 24 patches, average and worst | sigmoid 0.22 and 4.17 (cyan, outside sRGB), Smits 1.21 and 5.14, box 5.86 and 16.53 |
| Rendered textured chart, spectral against RGB per patch at 256 samples | sigmoid 1.3%, Smits 1.7%, box 8.5% on average; the measured chart 0.9% under all three |
| The methods' reflectance at 589 nm, spread between them | 32% on average |
| All wave kernels | compile clean |

## Problems hit and fixes

- Box spectra produced a negative reflectance for the out-of-gamut cyan patch; they are now clamped at 0.

## Shots to capture

- [ ] The ColorChecker scene under sodium, flipping Upsampling between Sigmoid, Smits and Box.
- [ ] The same flip under D65, where almost nothing changes except with box spectra.

## Explainers to build (Manim)

- Three different curves for the same red, their D65-weighted areas equal, then a vertical line at 589 nm cutting
  them at three different heights.
