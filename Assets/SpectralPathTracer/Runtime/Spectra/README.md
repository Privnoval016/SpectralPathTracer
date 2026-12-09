# Color pipeline

Every color in the renderer starts as something an artist picked or a lab measured and ends as a pixel on an sRGB
screen. In between it passes through a few color spaces, and each step from one to the next is a fixed transformation.
RGB mode carries three numbers per path. Spectral mode carries radiance at sampled wavelengths and converts it to color
only at the end, through CIE XYZ.

## The color spaces

| Space | What a value means | Linear in light? | Where it lives |
|---|---|---|---|
| Spectrum $L(\lambda)$ | radiance (or reflectance) at each wavelength, 360 to 830 nm | yes | paths in spectral mode, `MeasuredSpectrum`, sigmoid coefficients |
| CIE XYZ | how strongly the light drives the three CIE matching functions; $Y$ is luminance | yes | the accumulation sums in spectral mode |
| Linear sRGB | amounts of the sRGB screen's red, green and blue primaries; white is D65 | yes | material colors on the GPU, the sums in RGB mode, Display's output |
| Encoded sRGB | linear sRGB through the sRGB transfer curve, for 8-bit storage and screens | no | the color picker, PNGs, the camera target |
| CIELAB | XYZ relative to the D65 white, through cube roots; distance is visible difference | no | only the offline fit, to measure error |

D65 plays two roles. It is a light (the spectrum of white light in spectral mode) and a white point (the color sRGB
maps to (1, 1, 1) and CIELAB measures against).

## From authoring to the screen

```mermaid
flowchart TD
    subgraph AUTHOR["Authored or measured"]
        picker["Picker color<br/>encoded sRGB"]
        measured["MeasuredSpectrum<br/>curve over nm, from CSV or drawn"]
        emitter["Emitter on a shape<br/>blackbody at T, measured, lines or color,<br/>strength as luminance Y"]
    end

    subgraph CPU["CPU, when the scene compiles"]
        linear["Linear sRGB<br/>decode the transfer curve"]
        fit["SigmoidTable lookup<br/>reflectance: the color itself<br/>light: the color / 2 max, scale kept"]
        coeffs["Sigmoid coefficients<br/>c0, c1, c2 (and a scale)"]
        resample["Resample<br/>360 to 830 nm every 5 nm,<br/>lights normalized to Y = 1 times strength"]
        tocolor["Spectrum to linear sRGB<br/>integrate with D65 and the CMFs,<br/>then the XYZ to sRGB matrix"]
        planck["Blackbody<br/>Planck at T, scaled to Y = strength,<br/>resampled every 5 nm and integrated to a color"]
        cdf["WavelengthTable<br/>eye (x + y + z) mixed with every light<br/>by Light Share, 1% uniform floor,<br/>23,500 bins of 0.02 nm, as a CDF"]
        gauss["LineSpectrum<br/>Gaussian lines at the emitter's luminance,<br/>color integrated in sigma / 8 steps"]
    end

    subgraph GPU_RGB["GPU, RGB mode"]
        rgbpath["Generate, Shade, Resolve<br/>lanes are (r, g, b, 0)"]
        rgbsum["Sums of linear sRGB"]
    end

    subgraph GPU_SPEC["GPU, spectral mode"]
        lambda["Generate<br/>a hero lambda from the wavelength CDF, stratified per pixel,<br/>and three more at u + i / 4, p = each bin's probability"]
        evaluate["Shade<br/>reflectance: table or S(c0 l^2 + c1 l + c2)<br/>emission and sky: times D65(l)"]
        estimate["Resolve<br/>XYZ = L(l) cmf(l) / p / (4 integral of y-bar)"]
        xyzsum["Sums of XYZ"]
    end

    display["Display<br/>sum / count, XYZ to linear sRGB in spectral mode,<br/>exposure, clamp"]
    present["Present<br/>sRGB camera target encodes on write"]
    screen["Screen<br/>encoded sRGB"]

    picker --> linear
    linear --> fit --> coeffs
    measured --> resample
    measured --> tocolor
    tocolor -- "replaces the picker color" --> linear
    emitter -- "blackbody" --> planck
    emitter -- "measured" --> resample
    emitter -- "color, at Y = strength" --> fit
    emitter -- "lines" --> gauss
    gauss -- "line buffer" --> evaluate
    gauss -- "each line's area per bin, with erf" --> cdf
    gauss -- "emission color" --> rgbpath
    planck -- "emission color" --> rgbpath
    planck -- "spectrum buffer" --> evaluate
    planck -- "emission at each nm" --> cdf
    resample -- "emission at each nm" --> cdf
    cdf -- "wavelength CDF" --> lambda

    linear -- "albedo, emission, sky colors" --> rgbpath --> rgbsum --> display
    coeffs --> evaluate
    resample -- "spectrum buffer" --> evaluate
    lambda --> evaluate --> estimate --> xyzsum --> display
    display --> present --> screen
```

Offline, before any of this runs, `SigmoidTableBuilder` fits a sigmoid spectrum to every point of a 64^3 grid of
colors, measuring the error in CIELAB under D65, and `CieShaderTables` writes the matching functions and D65 into an
HLSL include. Both read the C# tables in `Cie`, so the CPU and the GPU use the same numbers.

## The transformations

| Step | Formula | Code |
|---|---|---|
| Decode encoded sRGB | $c \le 0.04045:\ c/12.92$, else $\left(\frac{c + 0.055}{1.055}\right)^{2.4}$ | `Color.linear` in `MaterialTable`, `EmissionResolver` and `SceneSky` |
| Spectrum to XYZ | $\mathrm{XYZ} = \int L(\lambda)\,\big(\bar x, \bar y, \bar z\big)(\lambda)\,d\lambda \,/\, \int \bar y\,d\lambda$ | `Cie.MatchingFunctions`, `MatchingFunctions` in `Cie.hlsl` |
| Wavelength pdf | $p_i = w_i / (0.02 \sum w)$ per nm in 0.02 nm bins, $w = 0.99\,[(1 - \alpha)\,v/\sum v + \alpha\,\ell/\sum \ell] + 0.01/470$, eye $v = \bar x + \bar y + \bar z$, light $\ell = L\,(\bar x + \bar y + \bar z)$ | `WavelengthDistribution`, `SampleWavelengthCdf` |
| One sample's XYZ | $\frac{1}{4}\sum_i L(\lambda_i)\,\bar{\mathbf x}(\lambda_i)/p(\lambda_i) \,/\, \int \bar y$ | `SpectrumToColor` in `SampledSpectrum.hlsl` |
| XYZ to linear sRGB | the 3x3 matrix from sRGB's primaries and D65 | `Cie.XyzToLinearSrgb`, `XYZ_TO_SRGB` |
| Linear sRGB to XYZ | that matrix's inverse | `Cie.LinearSrgbToXyz` |
| Encode for the screen | the inverse of the decode, done by the GPU on write | the sRGB camera target |
| Reflectance under D65 | $\mathrm{XYZ} = \int s\, D65\, \bar{\mathbf x}\, d\lambda \,/\, \int D65\, \bar y\, d\lambda$ | `MeasuredSpectrum.ReflectanceRgb`, `SigmoidFit` |
| Sigmoid spectrum | $s(\lambda) = \frac{1}{2} + \frac{x}{2\sqrt{1 + x^2}},\ x = c_0\lambda^2 + c_1\lambda + c_2$ | `EvaluateSigmoid`, `SigmoidSpectrum.Evaluate` |
| Textured albedo | each texel's sigmoid evaluated at $\lambda$, then blended, $\sum w_{ab}\,S(c_{ab}(\lambda))$, since $S$ of blended coefficients isn't the blended spectrum | `TextureTable` (bake), `TexturedReflectance` |
| Upsampling method | Sigmoid (default), Smits $0.94\,[\min\,W + (\text{mid} - \min)\,\text{CMY} + (\max - \text{mid})\,\text{RGB}]$, or Box (one block per channel, clamped at 0), chosen by the Upsampling setting | `UpsampledSpectrum`, `RgbSpectrum.At`, `SmitsSpectra` |
| Color to coefficients | trilinear lookup by largest channel, its value and the two ratios | `SigmoidTable.Lookup` |
| Light shape | coefficients of $\text{rgb} / 2\max$, times the scale $2\max$, times $D65(\lambda) \cdot \texttt{CIE\_D65\_SCALE}$ | `SigmoidTable.Unbounded`, `EmissionSpectrum` |
| Line | peak $\frac{s_i}{S}\frac{k}{\sigma\sqrt{2\pi}}$, $\sigma = 0.4247\,\text{FWHM}$; its share of a bin $[a, b]$ is $A\,[\Phi(\frac{b-c}{\sigma}) - \Phi(\frac{a-c}{\sigma})]$ | `LineSpectrum.GpuLines`, `LinesAt`, `WavelengthDistribution.LightWeights` |
| Blackbody | $B(\lambda, T) = \frac{2hc^2}{\lambda^5}\,\frac{1}{e^{hc/\lambda k T} - 1}$, peaking at $2.898 \times 10^6 / T$ nm | `Blackbody.Radiance` |
| Light at a luminance | scale by $\text{Strength}\cdot\int\bar y \,/\, \int B\,\bar y$, so $Y = \text{Strength}$ at every temperature | `Blackbody.Resample`, `Blackbody.Rgb` |
| Metameric black | $b = p - A^\top (AA^\top)^{-1} A p$ with $A$ the $3 \times 81$ matrix of each 5 nm sample's share of $D65\,\bar{\mathbf x}$, so $\rho + kb$ keeps $\rho$'s D65 color for any $k$ | `Metamers.Build` (Editor) |
| XYZ to CIELAB | $L^* = 116 f(Y/Y_w) - 16$, $a^* = 500\,(f(X/X_w) - f(Y/Y_w))$, $b^* = 200\,(f(Y/Y_w) - f(Z/Z_w))$, $f$ a cube root | `SigmoidFit.Lab` |

## Things that must stay true

- White stays white. A white wall is a flat reflectance of 1, a white light is D65 at $Y = 1$, and the two together
  come out sRGB (1, 1, 1). The furnaces check this in both modes.
- The sums in spectral mode are XYZ and stay signed in sRGB terms. A single wavelength is outside the sRGB gamut, so
  only the average over many samples is a displayable color. Only Display clamps.
- In split screen both paths above run every wave. The RGB sums go to the first buffer and the XYZ sums to the second,
  and Display converts only the spectral side.
- A locked wavelength skips the XYZ step: Resolve sums $L(\lambda_0)$ as gray, and Display multiplies by the
  wavelength's tint, the strip's gamut-mapped color scaled so its brightest channel is 1.
- Exact white and black albedos snap to flat spectra of 1 and 0 (a sigmoid with $c_2 = \pm 10^4$), since the fitted
  white only reaches 0.99986, which the locked furnace exposed.
- An `Emitter`'s light has luminance $Y$ equal to its Strength whatever its kind, temperature or color. RGB mode uses
  the color its spectrum integrates to, so the light itself matches across modes and only the bounces differ.
- Lines are never read at whole nanometres. The table integrates each one into its bins with `erf`, and each must be
  at least 0.05 nm wide (2.5 bins). The bin count is the generated `WavelengthBins` enum, read by C# and the shader.
- The wavelength pdf may have any shape as long as it is positive wherever light can be seen. The eye's half and the
  1% floor guarantee that, and every sample divides by the probability of the bin it was drawn from. Changing Light
  Share or stratification changes the noise and leaves the converged image the same.
- The Upsampling setting changes how every RGB color (albedos, textures, color lights, the sky) becomes a spectrum.
  Smits and box spectra are computed from linear RGB on the GPU, and the sigmoid from its baked coefficients. Lights
  stay shape times D65, so white is D65 under every method.
- A textured albedo is baked once per texture version. RGB mode gets linear colors, filtered by the hardware since
  linear RGB averages correctly. Spectral mode gets sigmoid coefficients, point-loaded and blended after evaluation.
  A texture wins over a measured reflectance, which wins over the fitted picker color.
- Every spectral inspector draws its spectrum through the same code the renderer uses (`ResolvedEmission.At`,
  `EmissionResolver.EmitterEmission`), and the measured datasets' sources are listed in `Data/Spectra/README.md`.
- Metamers match their originals under D65. RGB mode bakes every measured material under D65, so the RGB renderer
  can never separate them. Rebuild them from their `MetamerRecipe` after changing the originals or the lamp.
- AOVs are data and carry no light. Resolve accumulates them as they are, and Display skips the XYZ conversion for them.
- `Cie` (C#) is the single source of the CIE data. Regenerate `CieTables.hlsl` with Tools > Spectral Path Tracer >
  Generate CIE Shader Table after changing it, and rebuild the sigmoid table with Build Sigmoid Table after changing
  the fit.

The checkpoint devlogs cp-25, cp-26, cp-29, cp-30, cp-31, cp-32, cp-33 and cp-34 in `Docs/Checkpoints` walk through the
math step by step.
