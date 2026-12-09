# cp-64-spectral-media

Goal. Fog whose scattering depends on wavelength, so haze can turn blue light aside and leave red light through: the reason
the sky is blue and sunsets are red. The difficulty is sampling a scattering distance when every lane has its own $\sigma$.

## What changed

1. **`FogVolume.WavelengthExponent`** $p$: $\sigma(\lambda) = \sigma_{550}\,(550/\lambda)^p$. 0 is gray (the default, so every
   earlier scene is unchanged), about 1.3 is haze, 4 is Rayleigh. `GpuVolume` grew from 80 to 96 B.
2. **Per-lane fog** in `Media.hlsl`:
   - `FogLaneScale` gives each lane's $(550/\lambda)^p$.
   - `OpticalDepths` sums $\tau_t$ and $\tau_s$ per lane.
   - `Transmittance` returns $e^{-\tau_t}$ per lane.
3. **Spectral MIS for distances.**
   - `SamplePathScatter` picks one of the path's lanes evenly and samples the distance with that lane's $\sigma_s$.
   - `PathFlightWeight` weights every lane by its light over the mean of all lanes' pdfs. It replaces `PathAbsorption`.
4. **`Scenes/Showcases/Fog/RayleighTank.unity`**: a white beam (20 cm square, irradiance 25) through a 2 m tank of Rayleigh
   haze ($\sigma_{550} = 0.9$, albedo 1, $g = 0$) onto a white screen, seen from the side.

## The math

### Rayleigh

Particles much smaller than the wavelength scatter as $\lambda^{-4}$: $(650/450)^4 = 4.35$ times more blue than red.

### Blue from the side, orange looking through

It's one process seen from two places. The haze scatters blue out of the beam about 4 times more than red.
- **From the side**, the light that left the beam is what you see: mostly blue.
- **Looking through**, you see what's left, $T(\lambda) = e^{-\sigma(\lambda) d}$, with blue removed most: orange.

In the tank, $\sigma_{550}\, d = 1.8$:

| Wavelength | Transmittance |
|---|---|
| 450 nm | $e^{-4.0} = 0.018$ |
| 550 nm | $e^{-1.8} = 0.165$ |
| 650 nm | $e^{-0.92} = 0.40$ |

Rayleigh's own phase function, $\propto 1 + \cos^2\theta$, is the same for every wavelength. The color comes from how much
scatters, not where it goes.

### Spectral one-sample MIS for distances

Each lane $j$ would sample the distance with its own pdf. For a scattering at $t$ in volume $v$, or for passing the whole
segment to $d$:

$$p_j(t) = \sigma_{s,j,v}\, e^{-\tau_{s,j}(t)}, \qquad P_j = e^{-\tau_{s,j}(d)} .$$

We pick lane $c$ evenly from the path's $C$ lanes and sample with its pdf. Any lane could have been picked, so the balance
heuristic over lanes gives lane $k$

$$\frac{f_k}{\frac{1}{C}\sum_j p_j}, \qquad f_k = \sigma_{s,k,v}\, e^{-\tau_{t,k}(t)} \ \text{or}\ e^{-\tau_{t,k}(d)} .$$

Its expected value is $\int f_k$, so each segment's estimate is unbiased, and paths are products of such segments. The
weight never exceeds $C e^{-\tau_{a,k}} \le C$, since the mean includes $p_k/C$. Gray fog makes every lane's pdf equal, and
the weight reduces to cp-63's $e^{-\tau_a}$.

The same rule works in RGB mode, where the lanes are three fixed channels. That's why the lane is picked at random rather
than always using the hero.

### The MIS between strategies is unchanged

Joins, NEE and light tracing still ignore distance pdfs (cp-63), and their fixed segments take $e^{-\tau_t}$ per lane.

## Free or built?
- **Blue haze from the side, orange end-on** is tier 3. We gave the fog an extinction that falls with wavelength, and the colors fall out of scattering.
- **Spectral MIS over lanes for distances** is tier 4 noise machinery. It makes no color. It lets every lane sample a fog distance with its own $\sigma$.

## Decisions

**[Learn] How much more does 450 nm scatter than 650 nm under Rayleigh?** About 4.4x (right): $(650/450)^4 = 4.35$.
- *1.4x* is the plain ratio.
- *2.1x* is the square.
- *10x* is closer to 400 nm against 700 nm ($9.4$).

**[Learn] Why blue from the side and orange looking through?** The same scattering, seen as removed light and as sent light.
The answer given was the phase function.
- *Why one process:* the side sees what scattered out of the beam, mostly blue. Looking through sees what's left, blue
  removed.
- *The phase function* is the same for every wavelength under Rayleigh, and symmetric front to back.
- *Absorption*: Rayleigh haze doesn't absorb. It redirects, which is why the side glows.
- *Two different fogs* would need different particles along the two lines of sight, and it's the same haze.

**[Learn] How is lane $k$ weighted when one random lane set the distance?** $f_k$ over the mean of all lanes' pdfs (right).
- *Why it works:* it's one-sample MIS with lanes as strategies, unbiased and bounded by the lane count.
- *$f_k/p_{chosen}$* is unbiased but grows exponentially when lanes differ.
- *Keeping only the chosen lane* is 4 times the color noise, and biased in RGB mode, where red is always lane 0.

**[Decide] How does a volume describe $\sigma(\lambda)$?** A power-law exponent (recommended, chosen).
- It's one physical slider, the Angstrom exponent.
- *A measured spectrum* needs data and a picker.
- *An RGB tint* isn't a physical law.

**Notes during the round:**
- After Ch8, Ch10, Ch11 and the meshes, the learner wants a visuals pass (stills, videos, look-dev) and live-demo
  candidates.
- The learner asked why the prism-on-black prism is black. Answer: clear glass shows only what it reflects (the black sky)
  and what it transmits (the dark haze below). The beam inside clean glass has nothing to scatter it toward the camera, and
  fog is kept out of glass on purpose. A dim fill light, a faint rim light or a trace of scattering in the glass would reveal
  it, and these are noted for the visuals pass.

**Decisions made without asking, recorded for the video:**

- **The lane picked evenly from the path's active lanes**, so lanes ended at dispersive glass take no part.
- **The lane draw** reuses the free-flight dimension with the volume bits set to 255, which no volume uses.
- **RGB mode's channel wavelengths** are the sRGB primaries' dominant wavelengths: 612, 549 and 465 nm.
- **Per-segment MIS, not per path.** Each segment's estimator is unbiased on its own, and it needs no extra state in the
  path or the light vertices. pbrt-v4 instead carries per-lane path pdfs, which can be less noisy across many segments.
- **The tank's numbers**: $\sigma_{550} = 0.9$ over 2 m for a clearly orange spot, a 20 cm beam so the glow covers more line
  of sight, and irradiance 25 so the spot stays just under white.

## Problems hit

- **The first tank render clipped the spot to white.** The spot was about 15 times the glow. A wider, weaker beam balanced
  them.
- **At $\sigma_{550} = 0.5$ the spot looked pale yellow.** 0.9 made it orange.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console | clean |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| Light furnace | passes |
| FogBeamFloor (gray, absorbing) | 0.99999 path tracing, 0.99998 BDPT, of the closed form |

FogCornell with Rayleigh haze ($p = 4$, $\sigma_{550} = 2$), 512 samples, each channel over path tracing:

| Mode | Light tracing | BDPT |
|---|---|---|
| Spectral | 1.0019, 1.0020, 1.0024 | 1.0019, 1.0020, 1.0025 |
| RGB | 1.0001, 0.9996, 1.0027 | 1.0001, 0.9996, 1.0027 |

The strategies pick lanes independently, so their agreement checks the spectral MIS.

RayleighTank, 512 samples. Spectral: the haze glows blue at the entry and turns yellow along the tank, and the screen's spot
is deep orange-yellow. RGB is close but paler, since three channels approximate a smooth spectrum well. That makes a useful
point for the talk: spectral rendering matters most for sharp spectral features (dispersion, lines, metamers).

Stills: `Recordings/Stills/rayleigh-tank-spectral.png` and `rayleigh-tank-rgb.png`.

## Shots to capture

- [ ] RayleighTank spectral beside RGB: the blue entry and the orange spot.
- [ ] A slow sweep of the exponent from 0 to 4 in movie mode: gray fog turning into a blue haze and an orange spot.

## Explainers to build (Manim)

- A white beam crossing haze, blue arrows leaving sideways, the remaining spectrum drawn shifting toward red.
- Four lanes' exponential pdfs, one picked, the weight dividing by their average.
