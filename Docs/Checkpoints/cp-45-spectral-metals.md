# cp-45-spectral-metals

Goal. Gold from physics alone. A metal's index of refraction is complex, $\tilde n = n + ik$, and feeding measured
$n(\lambda)$ and $k(\lambda)$ into the Fresnel equations gives gold its yellow, copper its orange and silver its white.
Nobody picks the color.

Scene `Metals.unity`: the Cornell box with four 6 cm balls of gold, silver, copper and aluminium.

## What changed

1. **Data.** `Data/Spectra/Metals/Metals.csv` holds pbrt-v4's measured $n$ and $k$ for Au, Ag, Cu and Al (56 uneven
   points from 299 to 886 nm), imported by the existing CSV importer into `Metals{Metal}{N,K}.asset`.
2. **`MetalSurface`** (`N`, `K`) adds both tables to the spectrum pool and stores their indices in
   `SurfaceParams.x` and `y`, the side table the architecture review planned. `Surface.Pack` takes the pool so a
   surface can add its own tables. A metal missing a table packs as a gray mirror with a warning.
3. **RGB mode** gets the metal's head-on color under D65 in `Albedo` and uses Schlick's falloff. The integral is the
   new shared `Cie.ReflectanceRgb`, which `MeasuredSpectrum.ReflectanceRgb` now calls (its body moved verbatim).
4. **`Materials/Complex.hlsl`** has complex multiply, divide and principal square root on `float2`.
5. **`FresnelConductor`** and **`SampleMetal`** in `Bsdf.hlsl`: each lane reads its own $n$ and $k$ and is weighted by its
   own reflectance. `MaterialType.Metal` is a delta like the mirror.

## The math

### A complex index

Inside an absorbing material the wave's amplitude decays as it travels. Writing the index as $\tilde n = n + ik$ puts
that decay into the wave, $e^{i\tilde n\,2\pi d/\lambda} = e^{in\,2\pi d/\lambda}\,e^{-k\,2\pi d/\lambda}$, so the
intensity falls as

$$I(d) = I_0\,e^{-4\pi k d/\lambda}, \qquad \text{decay length } \frac{\lambda}{4\pi k} .$$

Gold in red light ($k = 3.14$): 16 nm. Glass ($k \approx 10^{-7}$): about half a meter. So all the light a metal doesn't
reflect becomes heat within nanometres, and a metal has no transmitted branch. 100 nm gold leaf lets through about
1% at 500 nm, 0.5% at 450 nm and 0.2% at 650 nm, which is why it looks green held up to a light.

### Fresnel with a complex index

The dielectric Fresnel equations hold unchanged with complex numbers, with $\tilde\eta$ the metal's index over the
air's:

$$\sin^2\theta_t = \frac{\sin^2\theta_i}{\tilde\eta^2}, \quad \cos\theta_t = \sqrt{1 - \sin^2\theta_t}, \quad r_s = \frac{\tilde\eta\cos\theta_i - \cos\theta_t}{\tilde\eta\cos\theta_i + \cos\theta_t}, \quad r_p = \frac{\cos\theta_i - \tilde\eta\cos\theta_t}{\cos\theta_i + \tilde\eta\cos\theta_t},$$

$$F = \tfrac12\left(|r_s|^2 + |r_p|^2\right).$$

$\tilde\eta$ here is the metal over the air, pbrt's `FrComplex` convention, the reverse of `FresnelDielectric`'s
$n_1/n_2$. Head-on, $\cos\theta_t = 1$ and both give

$$F_0 = \frac{(n - 1)^2 + k^2}{(n + 1)^2 + k^2} .$$

A large $k$ dominates the top and bottom, so $F_0 \to 1$ whatever $n$ is: gold's $n$ in red light is 0.17, below 1, yet
it reflects 94%.

### Gold, copper and silver

| Metal | $F_0$ at 450 nm | at 550 nm | at 650 nm | Looks |
|---|---|---|---|---|
| Gold | 0.386 | 0.847 | 0.940 | yellow |
| Copper | 0.553 | 0.634 | 0.941 | orange |
| Silver | 0.918 | 0.960 | 0.970 | white |
| Aluminium | 0.924 | 0.921 | 0.912 | slightly blue-white |

Gold's electrons absorb blue, which shows as the dip in its blue reflectance. Copper's edge sits further toward red,
near 560 nm, so it is redder.

### Weighting by $F$ per lane

A metal always reflects, and the share it doesn't is absorbed. The four hero lanes carry four wavelengths with
different $F$ (gold: 0.39 at 450 nm against 0.94 at 650 nm), so the path is weighted lane by lane, $\beta \leftarrow \beta\,F(\lambda_i)$,
which is exact and adds no noise. A glass-style coin needs one probability and can't match all four lanes.

### RGB mode

An RGB renderer has no wavelengths to look up $n$ and $k$ at. It gets the metal's head-on color under D65,
$\int F_0(\lambda)\,D65(\lambda)\,\bar{\mathbf x}(\lambda)\,d\lambda$ in linear sRGB, and Schlick's approximation
$F = F_0 + (1 - F_0)(1 - \cos\theta)^5$ toward white at grazing. That is what a typical RGB renderer does, so the split
screen compares honestly.

## Free or built?
- **Gold, copper and silver colors** are tier 3. We gave the metal measured $n(\lambda)$ and $k(\lambda)$, and the color falls out of the complex Fresnel equations. No color is chosen anywhere.
- **Metals in RGB mode** are not free. RGB mode gets a stored head-on color with a Schlick falloff, so the comparison is a computed color against a stored one.

## Decisions

**[Learn] Why are metals shiny?** Their large $k$ drives $F_0$ toward 1. Right. Gold's $n$ in red is 0.17, below 1,
so a large real index isn't the reason, smoothness decides mirror against matte rather than how much, and
reflection is coherent, not a re-emitted glow.

**[Learn] Why is gold yellow?** It reflects about 41% of blue and 94% of red (measured 0.386 and 0.940). Right. It
absorbs blue, not yellow, has no pigment, and only glows when red hot.

**[Learn] What happens to light that enters a metal?** It's absorbed within nanometres. The answer given was that it
refracts through like glass, but refraction needs the wave to survive inside: gold's decay length is 16 nm against
glass's half a meter, so nothing reaches far enough to refract. It isn't scattered back out (that is paint) or shifted
in color (fluorescence).

**[Decide] Which metals?** Gold, silver, copper and aluminium from pbrt-v4's tables, the classic four and the source of
our D65.

**[Learn] Check: what color is light through gold leaf?** Dim green. Right. The smallest $k/\lambda$ is near 500 nm.

**[Decide] Where do $n$ and $k$ live?** In the spectrum pool, with their indices in `SurfaceParams`. They are
tabulated spectra like measured reflectances, so they reuse the same tables and GPU lookup. A metal-only buffer would
copy that code, and fitting coefficients would lose copper's sharp edge.

**[Learn] Why weight by $F$ per lane instead of choosing?** The four lanes have different $F$. Right. Picking isn't
biased, $F$ isn't near 1 for gold's blue, and glass may use a coin because its $F$ barely depends on wavelength.

**[Decide] How does RGB mode show a metal?** The head-on color with Schlick's falloff, what a typical RGB renderer
does. Exact Fresnel at three wavelengths would make RGB mode partly spectral, and a gray mirror would misrepresent it.

**Why move `MeasuredSpectrum.ReflectanceRgb`'s body into `Cie`?** The metal's head-on color needs the same D65
integral of a different function, and one copy of the math is the rule (like `Cielab` in cp-37).

## Verification

| Check | Result |
|---|---|
| CPU head-on reflectance from the imported tables | gold 0.386 and 0.940 at 450 and 650 nm, copper 0.553 and 0.941, silver 0.918 and 0.970, aluminium 0.924 and 0.912 |
| GPU against exact complex Fresnel in Python, gold, wavelength locked, head-on | 0.38571 and 0.94013 at 450 and 650 nm, equal to 5 decimals |
| Same at $67.2^\circ$ near the ball's rim | 0.44775 and 0.93480, equal to 5 decimals |
| Cornell spectral and RGB, ColorChecker at 16 samples | byte-identical to cp-44 |
| Glass, mirror and white furnaces | unchanged |
| `Metals.unity` at 512 samples, spectral and split screen | gold yellow, copper orange, silver and aluminium near white, all tinted by the warm Cornell lamp |

At $67^\circ$ gold's red reflectance dips from 0.940 to 0.935, the $p$ polarization's minimum (the metal's version of
Brewster's angle), straight out of the complex arithmetic.

## Shots to capture

- [ ] The four balls in spectral mode, then split screen: RGB on the left, spectral on the right.
- [ ] Gold's $F(\lambda)$ curve next to the ball, the blue dip that makes it yellow.

## Explainers to build (Manim)

- A wave entering gold and dying within 16 nm, next to one crossing glass.
- $F_0 = \frac{(n-1)^2 + k^2}{(n+1)^2 + k^2}$ sweeping $k$ from 0 to 4 at $n = 0.2$, the reflectance rising to 1.
