# cp-48-real-glass

This checkpoint merges the roadmap's cp-48 (Sellmeier glasses) and cp-49 (absorbing glass).

Goal. Real glass in both senses. Its index comes from a catalog: Sellmeier coefficients, or an index and Abbe
number, instead of hand-tuned Cauchy numbers. And colored glass absorbs light along the way by Beer-Lambert's law, so
it deepens with thickness, and two filters stacked multiply their spectra wavelength by wavelength.

Scenes.
- `FilterStack.unity`: blue and yellow 5 mm filter slabs overlapping over the backlit bars, and a thin blue wedge
  whose thickness grows from 0 to 2 cm across one bar.
- `BacklitPrism.unity`: the wedge is now catalog N-SF11.

## What changed

1. **Index models** (`Runtime/Scene/Surfaces/`): `IndexModel` with `CauchyIndex` (A, B), `AbbeIndex` ($n_d$, $V_d$)
   and `SellmeierIndex` (catalog N-BK7, N-SF11, fused silica, diamond, or custom coefficients).
   `GlassSurface.Index` is a `[SerializeReference]` field with the subclass picker. An empty one is clear glass of
   index 1.5.
2. **The GPU reads a table.** `Pack` writes $n_d$ into `SurfaceParams.x` for RGB mode and clear glass. For
   dispersive glass it writes $n(\lambda)$ every 5 nm into the spectrum pool, with the table index in
   `SurfaceParams.y` (or $-1$). `SampleGlass` reads every lane's index from the table, so one GPU path serves any
   model, and the GPU never evaluates Sellmeier.
3. **Absorption.** `GlassSurface.AbsorptionDistance` (`SurfaceParams.w`, 0 is clear). For an absorbing glass, the
   albedo, or its measured reflectance spectrum, is what gets through that distance. Shade applies
   `GlassTransmittance` to every segment that ends on an absorbing glass's back face. Such glass skips the per-crossing
   tint, since the absorption now does the coloring.
4. **Migration.** The five existing glass materials had their `Ior` and `Dispersion` copied into a `CauchyIndex` by
   script. Then those fields were removed and the assets re-serialized.
5. **Data.** `Data/Spectra/Filters/Filters.csv`: box filters, blue (0.9 from 400 to 510 nm) and yellow (0.9 from
   490 to 700 nm), 0.02 elsewhere, made in this project. `Materials/Filters/FilterBlue` and `FilterYellow` (clear
   index, absorption distance 5 mm) and `Materials/Glass/SF11Glass`.
6. **Console warnings fixed.** Five shader warnings, addressed at the learner's request:
   - `EvalBsdf`, `PdfBsdf` and `UpsampledSpectrum` were "potentially uninitialized" from early returns. All three now
     have a single return, with their comments unchanged.
   - `SampleWavelengths` and `LaneReflectances` were warned "array reference cannot be used as an l-value, forcing
     loop to unroll". Their 4-lane loops are now marked `[unroll]`, which is what the compiler was already doing.
   - Images are byte-identical, and the console is empty after compiling and rendering in both modes.

## The math

### Sellmeier

Model the glass's electrons as springs with resonances in the ultraviolet and the infrared, and the index is

$$n^2(\lambda) = 1 + \sum_{i=1}^{3} \frac{B_i\,\lambda^2}{\lambda^2 - C_i}, \quad \lambda \text{ in } \mu\text{m}.$$

Cauchy's $A + B/\lambda^2$ is its two-term approximation far from those resonances. The presets reproduce their
catalogs:

| Glass | Source | $n_d$ | $V_d$ | $n(450)$ | $n(650)$ |
|---|---|---|---|---|---|
| N-BK7 | Schott | 1.5168 | 64.1 | 1.5253 | 1.5145 |
| N-SF11 | Schott | 1.7847 | 25.7 | 1.8192 | 1.7766 |
| Fused silica | Malitson 1965 | 1.4585 | 67.8 | 1.4656 | 1.4565 |
| Diamond | Peter 1923 | 2.4175 | 55.3 | 2.4454 | 2.4105 |

### The Abbe number

Opticians describe dispersion with one number, using the Fraunhofer lines F (486.1 nm), d (587.6 nm) and C (656.3 nm):

$$V_d = \frac{n_d - 1}{n_F - n_C}.$$

A lower $V_d$ means more dispersion. With Cauchy, $n_F - n_C = B\left(\frac{1}{\lambda_F^2} - \frac{1}{\lambda_C^2}\right)$,
so a given $n_d$ and $V_d$ fix

$$B = \frac{n_d - 1}{V_d\,(4.2321 - 2.3217)}, \qquad A = n_d - \frac{B}{\lambda_d^2}.$$

BK7's $V_d = 64.17$ gives $B = 0.0042$, cp-46's crown glass. `AbbeIndex` gives back exactly the $n_d$ and $V_d$ it is
given.

### Beer-Lambert

Light traveling a distance $t$ through an absorber of coefficient $\sigma(\lambda)$ keeps

$$T(t) = e^{-\sigma(\lambda)\,t}.$$

If $R(\lambda)$ is what survives the absorption distance $d$, then $\sigma = -\ln R/d$ and

$$T(t) = R(\lambda)^{t/d},$$

so no separate $\sigma$ table is needed. Each layer removes a fraction of what's left. Albedo 0.5 at $d$ leaves 0.25
at $2d$, never 0. The ratio between colors grows with thickness: 0.9 and 0.5 through $d$ become 0.66 and 0.06
through $4d$, so thick glass looks saturated.

The segment's length is `hit.T`, since refracted and reflected directions are unit length. Absorption is applied when a
ray hits a glass's back face, because that segment was traveled inside.

### Two filters

Stacked filters multiply per wavelength, $T = T_{\text{blue}}(\lambda)\,T_{\text{yellow}}(\lambda)$, which leaves only
the 490 to 510 nm band both pass: green, the reason blue and yellow paint make green.

## Findings

**The roadmap's "green spectrally, gray in RGB" doesn't hold.** Computed for the box filters before building:

| | Linear sRGB | $Y$ |
|---|---|---|
| Spectral (per-wavelength product) | (-0.089, 0.126, 0.058) | 0.075 |
| RGB (per-channel product) | (-0.088, 0.099, -0.034) | 0.050 |

Both are dark green, because RGB's green channel overlaps both filters. The spectral overlap is the right cyan-green
and 50% brighter, while RGB's is a duller pure green. The negative channels mean a 20 nm band is outside the sRGB gamut
(cp-55). The scene presents it as "same filters, different green", and the roadmap claim is corrected.

**Thickness pulls RGB to a primary.** Through the blue wedge, the spectral color settles on the filter's passband, a
medium blue, as thickness removes the 2% outside it. RGB deepens to pure, fully saturated blue, since the filter's
small green channel (0.106) raised to the 4th power vanishes, so RGB converges on its strongest channel, a color the
glass never had.

**SF11's stronger ghosts.** Through the SF11 wedge the ghost reflections are brighter than flint's, since its head-on
reflectance is about 8% against 4%.

## Free or built?
- **Catalog glasses such as N-SF11** are tier 3. Sellmeier and Abbe models only change how $n(\lambda)$ is written. The GPU reads a 5 nm table, and stronger dispersion gives wider rainbows with no further code.
- **Color deepening with thickness** is tier 3. Beer-Lambert per wavelength is the one model we wrote, as an absorption distance on the glass.
- **The overlap color of stacked filters** is tier 2. Transport multiplies the two transmission spectra at every wavelength, so the cyan-green needs no effect code. RGB multiplies three channels and gets a duller green.

## Decisions

**[Decide] How does glass describe its index?** An index-model strategy, tabulated into the spectrum pool. The GPU keeps
one table lookup for every model, and the existing glasses keep their numbers. Sellmeier on the GPU would need a second
table system for one formula, and fitting catalogs to Cauchy loses accuracy at the ends of the spectrum.

**[Learn] White light through a blue then a yellow filter?** Green. The answer given was gray, which would need every
wavelength dimmed alike. Each filter blocks a different half, so only the overlap survives. Black would need no
overlap at all, and filters never add wavelengths back.

**[Decide] How does an absorbing glass say how colored it is?** The albedo is the transmittance over an absorption
distance, so thickness deepens the color by itself and RGB uses the same law per channel. A separate $\sigma(\lambda)$
spectrum is hard to author by eye, and a per-surface tint ignores thickness.

**[Decide] Which demo scene?** The filter stack and the catalog wedge.

**[Decide] The filter result isn't green against gray. What should the demo show?** The filters, framed honestly as
"same filters, different green", with the thickness wedge, and the roadmap claim fixed.

**[Learn] Check: albedo 0.5 at $d$, what survives $2d$?** 0.25. The answer given was 0, which treats absorption as
subtracting a fixed amount: each layer removes a fraction of what reaches it, so stacked sunglasses still let a
quarter through.

**Decisions made without asking, recorded for the video:**

- **Merging cp-48 and cp-49, and the pace.** After cp-47, 46 checkpoints were left with about 8 working days, so the
  two glass checkpoints became one. Full teaching was briefly dropped for this checkpoint, then restored at the
  learner's request ("we can do full teaching tbh in this time frame").
- **The GPU never evaluates Sellmeier.** Tabulating $n(\lambda)$ every 5 nm on the CPU and linearly interpolating it is
  far below anything visible, and it keeps one GPU path. The cost is that dispersive scenes are no longer bit for bit
  the analytic Cauchy result.
- **Where $n_d$ is taken:** at 587.6 nm (helium d line), the catalog convention, where cp-46 used sodium's 589 nm.
  The difference in $n$ is in the fourth decimal.
- **Absorbing glass drops the per-crossing tint,** or the color would be applied twice, once at the surfaces and once
  along the path.
- **Migration by script, then removing the old fields.** Keeping `Ior` and `Dispersion` next to the new model would leave
  two ways to say the same thing.
- **The thickness wedge was re-oriented after its first render.** It was extruded toward the camera, so the view went
  through 12 cm of glass end-on and showed a dark sliver. It now lies across one bar, thickening from 0 to 2 cm, four
  absorption distances.
- **The first scene build failed with an empty error** and succeeded unchanged on a retry. The likely cause, though
  unconfirmed, is that it ran right after the filter CSV was written, before the asset database had imported it.

## Verification

| Check | Result |
|---|---|
| Console | no errors or warnings after recompiling all seven kernels and rendering both modes |
| Cornell spectral and RGB, ColorChecker, after the warning fixes | byte-identical |
| Sellmeier presets against catalogs | $n_d$ to 4 decimals, $V_d$ within 0.1 |
| `AbbeIndex` round trip | gives back exactly the $n_d$ and $V_d$ it was given |
| Migration | five glass materials, values kept, old fields removed from the assets |
| `FilterStack`, RGB and spectral at 256 samples | blue, yellow, and their overlap dark green in RGB and cyan-green and brighter in spectral; the wedge deepens to pure blue in RGB and to the passband's blue in spectral |
| `BacklitPrism` with N-SF11 | each bar a full rainbow band, wider than flint's |

## Shots to capture

- [ ] The filter overlap in split screen.
- [ ] The thickness wedge in both modes.
- [ ] A slow sweep of `AbbeIndex.Vd` from 70 to 20 on the wedge, the rainbows widening (movie mode).

## Explainers to build (Manim)

- Two transmittance curves multiplied wavelength by wavelength, leaving a sliver of green.
- Light fading through stacked glass layers, halving each time and never reaching zero.
- The three Fraunhofer lines on a dispersion curve, and $V_d$ as the curve's steepness.
