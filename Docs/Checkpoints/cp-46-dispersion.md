# cp-46-dispersion

Goal. Glass whose index depends on wavelength, so blue bends more than red and a prism can split white light. A path
carries four wavelengths along one direction, and at dispersive glass they would each leave in a different direction,
so the path keeps only its hero wavelength from there on, without bias.

Scenes. `Prism.unity`'s prism is now dispersive crown glass. `Furnaces/FurnaceDispersive.unity` has a dispersive glass
sphere that must stay flat and colorless.

## What changed

1. **`GlassSurface.Dispersion`**: Cauchy's $B$ in $\mu\text{m}^2$, default 0, with `Ior` as Cauchy's $A$. Packed into
   `SurfaceParams.y`, so every existing glass is unchanged.
2. **`CauchyIndex`** in `Bsdf.hlsl`. `SampleGlass` refracts by the hero's index in spectral mode and by $n_d$ (589 nm) in
   RGB mode.
3. **Per-lane reflection.** On the reflected branch at dispersive glass, lane $i$ is weighted $F_i/F_0$.
4. **`BsdfSample.SingleLane`** is set on the refracted branch at dispersive glass, and Shade then calls
   **`KeepHeroOnly`** (`PathState.hlsl`), which zeroes lanes 1 to 3's radiance and throughput and clears their flags.
5. `Materials/Glass/DispersiveGlass.asset` (crown glass, $A = 1.5046$, $B = 0.0042\ \mu\text{m}^2$, $n_d = 1.517$) and
   the dispersive furnace.

## The math

### Cauchy's equation

Glass's electrons respond more strongly to light nearer their ultraviolet resonance, so the index rises toward blue.
Over the visible range Cauchy's two-term fit is enough:

$$n(\lambda) = A + \frac{B}{\lambda^2}, \quad \lambda \text{ in } \mu\text{m}.$$

For crown glass, $n(450) = 1.525$, $n(589) = 1.517$, $n(650) = 1.515$. At $60^\circ$ incidence blue refracts to
$34.6^\circ$ and red to $34.9^\circ$, a third of a degree at one surface, which a prism's two faces add up and distance
spreads into a rainbow.

### Four lanes, one direction

Since cp-34 a path carries a hero wavelength and three rotated lanes, all along the same rays. At dispersive glass each
wavelength refracts differently, and following each in its own path would multiply paths by 4 at every crossing. Every
lane is a complete estimate on its own (the pixel's color is $\frac14\sum_i L_i/p(\lambda_i)$), so the path keeps lane 0,
refracts it by $n(\lambda_0)$, and ends lanes 1 to 3. Resolve divides by the share of live lanes, so the hero then
counts four times its share and the pixel gets $L_0/p(\lambda_0)$, the single-wavelength estimate from before cp-34.

Ending a lane ends its whole sample, light already gathered included. If a wall gave all four lanes direct light $w$
before the glass, the hero's $\times 4$ already returns $w$; keeping lanes 1 to 3's copies would give $4w$ with Resolve's
scaling, or $\frac74 w$ without it, and moving them into lane 0 would also file other wavelengths' light under
$\lambda_0$.

### The reflected branch

Reflection sends every wavelength the same way, so lanes survive it. The branch is chosen with the hero's probability
$F_0$, so each lane divides its own share by that probability:

$$w_i = \frac{F_i}{F_0}, \qquad w_0 = 1, \qquad \text{refracted hero: } \frac{(1 - F_0)\,\eta_0^2}{1 - F_0} = \eta_0^2 .$$

Lane $i$'s transmitted light is never followed, yet the estimate stays unbiased because the lanes are interchangeable:
each lane's wavelength has the same distribution, so in expectation lane $i$'s reflected light equals lane 0's, and
$E\left[\tfrac14\sum_i F_i R_i\right] + E\left[(1 - F_0)\,T_0\right] = E\left[F R + (1 - F)\,T\right]$ at one wavelength.

### The furnace stays flat

Each wavelength alone sees a lossless closed object in a uniform white sky, which reads exactly 1, so the mixture is 1
and white. Dispersion moves light between directions that all look the same, and passive optics can't make radiance
higher than its source anywhere.

## Free or built?
- **Prism colors and diamond fire** are tier 3. We gave glass an index that depends on wavelength, and the colors fall out of refraction bending each wavelength by a different amount.
- **Hero-only lane termination** is tier 4. Four wavelengths leave dispersive glass in four directions, so the path keeps one. This is transport machinery we built to stay unbiased, not an effect.

## Decisions

**[Learn] What does the dispersive furnace show?** Still flat 1. The answer given was bluer in the middle, but blue
reaching the middle comes from some direction of a sky that is equally white everywhere, and radiance is conserved
along rays. Fringes need contrast (cp-47), and lossless glass doesn't darken.

**[Learn] Four lanes disagree on a direction. How does the path continue?** Continue the hero and end the other three.
The answer given was to split into four paths, which is physically exact but multiplies paths by 4 at every crossing,
past the one slot per pixel the wavefront has. Keeping all four on the hero's direction gathers other wavelengths' light
from the wrong place, and the average direction belongs to no wavelength.

**[Learn] Which wavelength bends more?** Blue, since its index is higher. Right.

**[Learn] How does the estimate stay unbiased after lanes end?** The hero alone is a full estimate, and Resolve's
live-lane scaling counts it 4 times. The answer given was to multiply the hero by its pdf, which cancels the $1/p$ and
weights wavelengths by how often they are drawn. Adding the ended lanes' light to the hero files it at the wrong
wavelength, and doing nothing leaves glass 4 times too dark.

**[Learn] What happens to light lanes 1 to 3 already gathered?** Throw it away too. The answer given was to move it into
the hero, which counts the earlier light four times and at the wrong wavelengths.

**[Learn] Lane $i$'s weight on the reflected branch?** $F_i/F_0$. Right.

**[Decide] How does glass describe dispersion?** `Ior` as Cauchy's $A$ plus a Cauchy $B$, default 0, so every existing
glass is unchanged. Sellmeier's six coefficients need the side table and come in cp-48, and an Abbe number is one more
formula to explain.

**[Decide] Which index does RGB mode use?** $n_d$ at 589 nm, the catalog index, so RGB glass refracts like the real
glass but never disperses, which is cp-47's point. Cauchy's $A$ is below every visible index, and one index per channel
fakes three-color dispersion no RGB renderer has.

**A check question that was wrong.** The round asked whether the furnace would notice a `KeepHeroOnly` that forgot to
zero lanes 1 to 3's radiance. It wouldn't: a camera ray's first hit is the glass, so nothing has been gathered yet when
lanes end. The question's options didn't say so clearly. The verification below adds a test that can see that bug.

## Verification

| Check | Result |
|---|---|
| Shaders | compile with no messages |
| Cornell spectral and RGB, ColorChecker at 16 samples | byte-identical to cp-45 |
| MirrorBox (non-dispersive glass ball) at 1024 samples | byte-identical to cp-44, so $B = 0$ glass is untouched |
| Dispersive furnace | mean (1.00005, 0.99992, 0.99997), off by 0.00008 and colorless |
| Glass and white furnaces | unchanged |
| Prism with $B = 10^{-7}$ (lanes end) over $B = 0$ (lanes kept), 1024 samples | whole image 1.0001 / 0.9998 / 1.0005, 48 blocks 0.995 to 1.004 |
| Dispersive prism at 1024 samples | colored speckle on and around the prism, no clean rainbow yet |

**Termination is unbiased.** $B = 10^{-7}\ \mu\text{m}^2$ changes the index by less than $10^{-6}$, far too little to see,
but it makes every refraction end lanes 1 to 3, including light the walls passed on before the prism. Its image agrees
with the $B = 0$ image, where lanes are never ended, to 0.05% overall and 0.5% per block. A `KeepHeroOnly` that kept the
ended lanes' earlier light would show here as blocks too bright where walls light the prism, the bug the furnace can't
see.

**The cost.** Past the glass a path is single-wavelength again, so pixels in the dispersive furnace range from $-0.26$
to $2.38$ (one wavelength in sRGB is a saturated color, sometimes negative in a channel) where plain glass stays within
0.63 to 1.36, and the prism and its caustics are speckled with color. The means are exact. The room's soft light can't
show a clean rainbow, since every direction contributes every color; that needs a narrow beam through the prism, which
is cp-47.

## Shots to capture

- [ ] The dispersive prism in the Cornell box, then cp-47's backlit version.
- [ ] The path inspector through the prism: four wavelengths before it, one after.

## Explainers to build (Manim)

- Four colored rays riding one path into glass, three fading out at the surface and the hero bending on.
- $n(\lambda)$ for crown glass from 400 to 700 nm, and the refraction angle it gives at $60^\circ$.
