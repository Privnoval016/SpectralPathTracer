# cp-44-fresnel

Goal. Glass that is also a partial mirror. Every glass surface reflects a fraction $F$ of the light and transmits the
rest, about 4% head-on and rising to 100% at grazing angles and at the critical angle inside. Each glass hit now
reflects or refracts with those fractions, which brightens glass edges and puts reflections on the ball and the
prism.

## What changed

1. **`FresnelDielectric(cosIn, eta)`** in `Bsdf.hlsl` returns the exact unpolarized reflectance, 1 past the critical
   angle.
2. **`SampleGlass`** reflects with probability $F$ and refracts otherwise, so the reflected branch weighs 1 and the
   refracted branch $\eta^2$. Its `Pdf` is the probability of the branch taken, for Ch7's MIS. It uses `u.x` of the
   bounce's 2D sample, so no sampler slot moved and every non-glass image is unchanged.

## The math

### The Fresnel equations

Light is a transverse wave with two polarizations, the electric field perpendicular to the plane of incidence ($s$)
and in it ($p$). Matching the fields across the boundary gives their reflected amplitudes,

$$r_s = \frac{n_1\cos\theta_i - n_2\cos\theta_t}{n_1\cos\theta_i + n_2\cos\theta_t}, \qquad r_p = \frac{n_2\cos\theta_i - n_1\cos\theta_t}{n_2\cos\theta_i + n_1\cos\theta_t},$$

and unpolarized light reflects their average power,

$$F = \tfrac12\left(r_s^2 + r_p^2\right).$$

Dividing through by $n_2$ puts them in terms of $\eta = n_1/n_2$, the ratio the code already uses:
$r_s = (\eta\cos_i - \cos_t)/(\eta\cos_i + \cos_t)$ and $r_p = (\cos_i - \eta\cos_t)/(\cos_i + \eta\cos_t)$, with
$\cos_t$ from Snell. When $\sin^2\theta_t = \eta^2(1 - \cos^2\theta_i) \ge 1$ there is no transmitted ray and
$F = 1$.

Head-on both reduce to

$$F_0 = \left(\frac{n_1 - n_2}{n_1 + n_2}\right)^2 = \left(\frac{-0.5}{2.5}\right)^2 = 0.04$$

for glass: 2% for water ($n = 1.33$) and 17% for diamond ($n = 2.42$). $F$ stays near $F_0$ until about $50^\circ$, then
climbs to 1 at grazing. $r_p$ passes through zero at Brewster's angle, $\tan\theta_B = n_2/n_1$ ($56.3^\circ$ for glass),
which is why polarized sunglasses cut glare off water.

### Choosing a branch

Following both the reflection and the refraction doubles the paths at every glass hit. Instead the path reflects with
probability $F$ and refracts with probability $1 - F$, and divides each branch's contribution by its probability:

$$\text{reflect: } \frac{F}{F} = 1, \qquad \text{refract: } \frac{(1 - F)\,\eta^2}{1 - F} = \eta^2 .$$

On average, $F\cdot 1 + (1 - F)\cdot\eta^2$, exactly what following both would give, so the choice is unbiased. Because
the probabilities equal the branches' shares of the light, the weights don't depend on $F$ at all, so the choice adds
no noise of its own beyond which branch is taken.

For a closed glass object every path's weights still multiply to 1 (reflections give 1, each crossing in pairs with a
crossing out), so the glass furnace stays exactly 1.

## Free or built?
- **Fresnel reflection** is tier 1. Every physically based path tracer has it. We wrote the exact equations and the reflect or refract choice into the glass BSDF, and nothing about it is spectral.

## Decisions

**[Learn] How much does glass reflect head-on?** 4%. The answer given was 67%, which is $1/1.5$, an index ratio rather
than a reflectance. Reflectance comes from how different the two indices are, squared, so a window reflects your faint
image at night (4%) and glass in oil of the same index vanishes. 0% would mean no head-on reflection at all and 50% has
no physical basis.

**[Learn] Why pick one branch instead of following both?** Following both explodes, $2^k$ paths after $k$ glass hits,
past what the wavefront queues hold. Right. Following both is exact too, just costly. Threads could queue more rays, but
the cost is the problem, and the reflection is far from negligible at grazing angles.

**[Learn] What weight does the reflected branch get?** 1, its share $F$ over its probability $F$. The answer given was
$1/F$, which divides by the probability but forgets the branch carries only $F$ of the light. With $F = 0.04$ a
reflected path would carry 25 times the light, and the average per hit would be
$0.04\cdot 25 + 0.96\cdot\frac{1}{0.96} = 2$, doubling the light at every surface. $F$ alone averages to
$F^2 + (1 - F)^2 \approx 0.92$, too dark, and $F^2$ squares that loss. A follow-up check was answered right: $1/F$ weights
would read about 2 per glass hit.

**[Decide] Which formula?** Exact dielectric Fresnel, the polarization average. A few more multiplies than Schlick's
$F_0 + (1 - F_0)(1 - \cos)^5$, exact at every angle and from inside the glass, and it reaches 1 exactly where
`refract` reports total internal reflection.

**Why reflect when `refract` returns zero even if $u \ge F$?** At the critical angle the two tests could disagree by a
hair of rounding, and then the ray would leave with a zero direction.

## Verification

| Check | Result |
|---|---|
| Shaders | compile with no messages |
| Cornell spectral and RGB, ColorChecker at 16 samples | byte-identical to cp-43 |
| Glass furnace, spectral | mean off by 0.00008 |
| Glass furnace, RGB | mean 0.99996 (off by 0.00004); pixels 0.633 to 1.359 |
| Same with Russian roulette off | mean exactly 1.00000, pixels 0.9375 to 1 |
| Mirror and white furnaces | unchanged |
| MirrorBox at 1024 samples | the lamp and the room reflected on the glass ball, a brighter rim, the caustic kept |

**Why the glass furnace is no longer exact per pixel.** In cp-43 every ray that entered the sphere left at the next
hit, back at throughput 1, so roulette (from depth 1) never fired. Now a ray can reflect inside, carrying throughput
$\eta^2 = 0.444$ at depth 1, and roulette kills it with probability 0.556 and scales survivors by $1/0.444$. That is
unbiased noise, and with roulette off the mean is exactly 1. The pixels still at 0.9375 ($30/32$) are rays near the rim,
where $F$ inside is high and a ray can reflect more than the 16-bounce cap allows, an honest truncation loss. The glass
furnace's expectation now checks the mean (tolerance 0.001), like the two-plane furnace.

## Problems hit and fixes

- The RGB glass furnace failed its every-pixel check after Fresnel. Russian roulette on internally reflected paths and
  the bounce cap explain all of it (roulette off gives a mean of exactly 1), so the furnace checks the mean now.

## Shots to capture

- [ ] The glass ball before and after Fresnel: the reflected lamp and room on its surface, and the bright rim.
- [ ] A slow camera orbit around the prism, its faces turning to mirrors at grazing angles.

## Explainers to build (Manim)

- $F(\theta)$ for glass from 0 to $90^\circ$, $s$ and $p$ separately, $p$ dipping to zero at Brewster's angle, then the
  same curve from inside reaching 1 at $41.8^\circ$.
- A coin flip at a glass surface with probability $F$, and the weights coming out 1 and $\eta^2$.
