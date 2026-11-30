# cp-34-hero-wavelength

Goal. Let each spectral path carry four wavelengths instead of one. Since cp-24 a path's spectrum has been four lanes
wide, but only lane 0 ever held a wavelength. Hero wavelength sampling (Wilkie and colleagues, 2014) draws one "hero"
wavelength as before and spreads three more evenly from it, and all four ride the same path. The expensive part,
finding where the light goes, is shared, so each path reports four colors for about the price of one.

Every spectral scene uses it; there is no setting. The furnaces, `CornellBox.unity` and `BlackbodySweep.unity` show it
best at low sample counts.

## What changed

1. `SampleWavelengths` fills lane $i$ with the wavelength at $u_i = \operatorname{frac}(u + i/4)$ through the scene's
   wavelength CDF, each with its own pdf from the table.
2. `ALL_LANES` is all four lanes in spectral mode, and `StartingLanes()` gives a new path all of them, or lane 0 alone
   while the wavelength is locked.
3. Nothing else needed to change: every material, light, table and texture function has evaluated all four lanes since
   cp-24, `SpectrumToColor` already averages $L\,\bar{\mathbf x}/p$ over them, and Resolve's survivor scaling becomes 1
   with four live lanes.

## Decisions

**[Learn] Why rotate the hero instead of drawing four independent wavelengths?** They spread evenly. Right. One lane
lands in each quarter of the distribution, so every path samples blues, greens and reds together; four independent
draws can clump, three in the greens, which brings back per-pixel color speckle. It is stratification within a path
instead of across samples. It isn't about saving three random numbers (the image would differ), independent draws
would also be unbiased (each lane still divides by its own pdf), and a `float4` doesn't need related values.

**[Learn] Why can the lanes share a bounce off a diffuse wall but not through glass?** Glass bends each wavelength
differently. Right. A Lambertian direction is drawn from the cosine distribution whatever the wavelength, so one
direction serves all four and only the reflectance differs per lane. Snell's law, $n_1\sin\theta_1 = n(\lambda)\sin\theta_2$,
gives each wavelength its own angle. Absorption only scales lanes, which the throughput already handles, and a prism
changes the path itself. At cp-46 a dispersive hit keeps the hero lane and ends the others, which Resolve's survivor
scaling already accounts for.

**[Decide] Where does the rotation happen?** In the CDF: $u$ is rotated, then each lane goes through the scene's
table. Every lane keeps cp-30's importance sampling and stratification, and each lane's pdf is simply the table's.
Rotating the wavelength itself by a quarter of 360 to 830 nm, as pbrt-v4 does with uniform sampling, would put the
rotated lanes outside the scene's distribution and make each lane's pdf a sum over all four rotations.

**[Decide] What does a locked wavelength do with four lanes?** Lane 0 only, the others masked off, so locked renders,
the contact sheet and the locked furnace stay exactly as they were. Filling all four with the lock would add nothing,
since the four lanes would be identical.

## The math

Each lane $i$ is drawn as $\lambda_i = F^{-1}(\operatorname{frac}(u + i/4))$ with pdf $p(\lambda_i)$ from the same table.
Since $\operatorname{frac}(u + i/4)$ is uniform whenever $u$ is, every lane on its own is distributed by $p$, so each
lane's $L(\lambda_i)\,\bar{\mathbf x}(\lambda_i)/p(\lambda_i)$ is an unbiased estimate, and so is their average

$$\mathrm{XYZ} = \frac{1}{4}\sum_{i=0}^{3} \frac{L(\lambda_i)\,\bar{\mathbf x}(\lambda_i)}{p(\lambda_i)} \bigg/ \int \bar y.$$

The lanes are evenly spread through $u$, which is what lowers the variance of the average.

## Verification

| Check | Result |
|---|---|
| RGB at 8 samples, against cp-33 | byte-identical |
| Locked at 550 nm, 8 samples | byte-identical |
| Locked furnace at 550 nm | every pixel exactly 1.05214 |
| Spectral furnace, 32 samples | mean off by 0.00002; per-pixel range 0.95 to 1.03, against 0.81 to 1.25 with one lane |
| Two-plane furnace | mean off by 0.00017 |
| Cornell box at 64 samples, relMSE and RMSE | 1.02 and 0.168 before, 0.33 and 0.100 after: 3.1 and 2.9 times less variance |
| 1800 K box | 0.73 and 0.195 before, 0.34 and 0.132 after: 2.2 times |
| `SodiumBox` at Light Share 1 | 0.535 and 0.137 before, 0.531 and 0.136 after: no change |

Under sodium the lines hold almost all of the CDF, so the four rotated lanes all land on the same doublet and carry
nearly the same wavelength. Only one color of light is in the room, and the noise left is from bounce directions,
which shared lanes can't reduce.

## Shots to capture

- [ ] The Cornell box at 16 samples, one lane against four, in a wipe.
- [ ] The spectral furnace at 8 samples, before and after: speckle to nearly flat.

## Explainers to build (Manim)

- Four wavelengths riding one path through the box, then splitting at a prism.
- A uniform $u$ and its three quarter rotations mapped through the CDF to four evenly spread wavelengths.
