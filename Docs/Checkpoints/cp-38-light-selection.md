# cp-38-light-selection

Goal. Spend shadow rays where the light is. cp-37 picked every light with the same chance, which wastes most shadow
rays when one lamp outshines the rest. Now each light is picked mostly in proportion to its power, through an alias
table that costs the same whether there are two lights or two thousand.

Scene `ManyLights.unity`: the Cornell box with eight small LEDs on the back wall, each a measured CIE white LED from
cp-35 at exactly 1% of the ceiling lamp's power. Flip Light Selection between Uniform and Power in the settings to
see the difference.

## What changed

1. **Light power.** `LightTable` gives each light the luminance power $\Phi = \pi A Y$, with $Y$ from the material
   entry's linear RGB (`MaterialTable.EmissionOf`, which replaced cp-37's `IsEmissive`).
2. **Pick probabilities.** $P_i = 0.9\,\Phi_i / \sum \Phi + 0.1 / N$, stored in `GpuLight.PickProbability` (the old
   `Padding` slot, so the struct stays 80 bytes).
3. **Alias table.** `AliasTable` (Scene/Compilation) turns any list of probabilities into `GpuAliasEntry`
   `{Threshold, Alias}` columns with Vose's method and owns their buffer. `LightTable` owns one, bound as
   `_LightAlias`.
4. **The pick.** `SelectLight` in `Lights.hlsl` takes column $\lfloor uN \rfloor$ and compares the remainder with
   the column's threshold, then reads the picked light's `PickProbability`.
5. **Light Selection setting.** `LightSelection { Uniform, Power }` on `PathTracerSettings` (default Power), carried
   through `RenderParams` (so switching restarts accumulation) to `FrameConstants._LightSelection` at offset 244.
   Uniform is exactly cp-37's pick.
6. **`ManyLights.unity`**, built by a script from CornellBox.

## The math

### What to pick by

NEE picks light $\ell$ with probability $P(\ell)$ and divides by it, so any $P$ that is never zero for a light that
contributes gives the right average. The noise depends on how well $P$ matches each light's share of the light at
the shaded point. With one lamp giving 91% and nine LEDs giving 1% each, a uniform pick returns $10 c_i$ for share
$c_i$:

$$E[X] = \tfrac1{10}(9.1 + 9 \times 0.1) = 1, \qquad E[X^2] = 10 \sum c_i^2 = 8.29, \qquad \text{Var} = 7.29 .$$

Picking with $P_i = c_i$ returns $c_i / c_i = 1$ every time, so the variance is 0. A light's real share at a point
also depends on distance, angle and shadow, so a pick that only knows each light's total power can't reach zero, but
it gets close wherever one light dominates.

### A light's power

A one-sided diffuse emitter sends radiance $L$ into its front hemisphere, so each square meter emits

$$\int_{H^2} L \cos\theta \, d\omega = L \int_0^{2\pi}\!\!\int_0^{\pi/2} \cos\theta \sin\theta \, d\theta \, d\phi = \pi L ,$$

and the whole light emits $\Phi = \pi A L$. A sphere emits from its whole surface, $\Phi = 4\pi^2 r^2 L$. The weight
uses luminance $Y$ in place of $L$, so it is one number for all four hero wavelengths and for RGB mode.

### The defensive mixture

$$P_i = (1 - s)\,\frac{\Phi_i}{\sum_j \Phi_j} + \frac{s}{N}, \qquad s = 0.1 .$$

Every light gets at least $s/N$, so $1/P_i \le N/s$. A light whose luminance underrates it, like a deep violet lamp,
can't turn into fireflies, and a light whose weight rounds to zero can't vanish. That last case matters because of
cp-37's suppression rule: a table light's emission found by a bounce is skipped after an NEE vertex, so a table light
NEE never picks would never be counted. One light keeps $P = 0.9 + 0.1 = 1$.

### The alias table

Scale the probabilities to heights $h_i = N P_i$, which average 1. Put columns with $h < 1$ in a small list and the
rest in a large list. Repeatedly take a small column $s$ and a large column $l$, set $s$'s threshold to $h_s$ and its
alias to $l$, and take the empty space on top of $s$ out of $l$:

$$h_l \leftarrow h_l - (1 - h_s) .$$

Each step finishes one column, so the build is $O(N)$. Whatever is left at the end is 1 up to rounding and keeps its
whole column. For probabilities 0.5, 0.3, 0.2 the heights are 1.5, 0.9, 0.6, and the columns come out as
`{1, 0}`, `{0.9, 0}`, `{0.6, 0}`. Light 0 is picked with $\tfrac13(1 + 0.1 + 0.4) = 0.5$.

To pick, one uniform $u$ is enough:

$$c = \lfloor uN \rfloor, \qquad r = uN - c, \qquad \ell = \begin{cases} c & r < T_c \\ \text{alias}_c & \text{otherwise.} \end{cases}$$

Given the column, $u$ is uniform inside $[c/N, (c+1)/N)$, so $r$ is uniform on $[0, 1)$ and independent of $c$. A
24-bit $u$ leaves about $24 - \log_2 N$ bits for $r$. The probability of getting light $j$ sums over every route to
it,

$$P(j) = \frac1N\Big(T_j + \sum_{c\,:\,\text{alias}_c = j}(1 - T_c)\Big) = P_j ,$$

which is what NEE divides by.

## Free or built?
- **Clean light with many lamps** is tier 4. Picking lights by power changes no color or shadow. It only spends shadow rays where the light is.

## Decisions

**[Learn] A room has one lamp at 91% of the light and nine LEDs at 1% each. What goes wrong with a uniform pick?**
Unbiased but noisy. Right. The average stays exact since each pick divides by its probability, but the variance per
sample is 7.29 against 0 for a pick that matched the shares. It isn't biased toward the LEDs, since dividing by $P$
undoes how often each is picked. The noise isn't the same either, as the variance shows. Nothing clamps, since the
sums are floats.

**[Learn] What power does a one-sided diffuse area light emit?** $\pi A L$. Right, from integrating
$L\cos\theta$ over the hemisphere. $AL$ skips the integral over directions and is per steradian. $2\pi AL$ forgets
the cosine and overcounts grazing light. $4\pi AL$ counts a back the light doesn't have, and still forgets the
cosine.

**[Learn] Why an alias table on the GPU instead of a CDF and binary search?** Constant time with no loop. Right. A
pick is one read and one comparison for every thread, while a binary search over 1000 lights takes 10 dependent reads
at addresses that differ between neighboring threads. A discrete CDF isn't biased, the alias table takes more memory
than a CDF (two numbers per light), and both are rebuilt in $O(N)$ when a power changes.

**Is a binary search fine on the CPU?** Yes, a CPU thread runs alone, so there is no lockstep divergence, and ten
steps are nothing. Two things still hold. Every place that picks a light must report the same $P_i$. A CDF is also
monotonic in $u$, so stratifying $u$ helps it, which is why the wavelength CDF from cp-30 stays a CDF. The alias
method scrambles that order, and the light pick isn't stratified.

**[Decide] What should a light's pick weight be?** Luminance power $\pi A Y$. It weights lights by how bright they
look, which is how visible noise is weighted, and gives one table for RGB, spectral and Ch7's light subpaths. Flat
visible power would weight an 1800 K lamp 2.5 times as much as a 6500 K one of the same luminance, most of it deep
red the eye barely sees. The max RGB channel would pick a blue LED about 14 times as often per unit of luminance, and
isn't a physical quantity. The cost of luminance is that deep blue and violet lamps get fewer picks, which the mixture
below bounds.

**[Learn] In Vose's build, what is the tall column's height after it tops up a short one?** $h_l - (1 - h_s)$. Right.
It gives exactly the empty space on top of the short column. Giving $h_s$ overcounts it, since only $1 - h_s$ was
free. Giving a whole column takes too much. Keeping its height would count the shared piece twice and the columns
would sum to more than $N$.

**[Learn] A table light ends up with pick probability 0 but still emits. What happens?** It vanishes. Right. NEE
never picks it, and suppression skips its emission whenever a bounce hits it after an NEE vertex, so only the camera
seeing it directly survives. It isn't found by bounces like a light outside the table. There is no NaN, since a light
that is never picked never divides by its 0. Zero weight isn't zero light, either: a weight can round to 0, and a
violet line can be strong in $Z$ while nearly absent in $Y$.

**[Decide] How do we keep every pick probability above zero?** Mix in 10% uniform. It bounds $1/P_i \le 10N$ and
closes both traps, at a small cost when one light dominates (the 91% lamp drops from 0.91 to 0.829). Leaving
zero-weight lights out handles only exact zeros, so a weight of $10^{-6}$ stays in with a firefly-sized $1/P$. Pure
power leaves both traps open.

**[Decide] Where do the alias entries and pick probabilities live?** A reusable `AliasTable` class with its own
buffer, and each light's probability in `GpuLight`'s `Padding` slot. Ch7's light subpaths and any later discrete
choice reuse the class, and MIS can read $P_j$ by `LightId` without the table. Putting everything in `GpuLight` would
grow it to 96 bytes and tie the alias logic to lights. Computing the pdf on the GPU would make every reader repeat the
mixture formula, and two copies of a pdf formula are how a renderer ends up biased.

**[Learn] Can the pick reuse the remainder of one random number?** Yes, the remainder is uniform. Right. Given the
column, $u$ is uniform inside it, so $uN - c$ is uniform on $[0, 1)$ whichever column it was. The two aren't
correlated, since the column uses only the integer part. Nothing depends on $N$ being a power of two, and the table
doesn't shuffle anything. It costs no new sampler slot, so every other draw is unchanged.

**[Learn] After the GPU picks light $j$, what does NEE divide by?** Light $j$'s `PickProbability`. Right. It is the
total over $j$'s own column and every column that aliases to it, which the table was built to equal. $1/N$ is only
the column's chance and would make the ManyLights lamp about 7.6 times too bright. A threshold is a conditional
chance, not a probability of the light. Threshold over $N$ counts only the own-column route and makes light 0 of the
example 1.5 times too bright.

**[Decide] Which scene shows light selection?** `ManyLights.unity`, a copy of the Cornell box with eight LEDs at 1%
each. It changes one thing against cp-37, and the noise check can measure it. A city of random lamps teaches the same
lesson with more layout work. Adding lamps to CornellBox would break one demo per scene and its noise reference.

**[Decide] How do we compare the two picks?** A Light Selection setting, like cp-33's Upsampling. The presentation
can flip it live, and the noise check measures both without editing shaders. Its branch reads a frame constant, so
every thread takes the same side.

**[Decide] The CIE LEDs are all white LEDs at different color temperatures. Keep them?** Yes. They are measured
lamps from cp-35, and the demo is about noise. Saturated colored lamps at the same luminance would be more striking
but not measured, and a blue lamp at equal $Y$ emits far more in $Z$, which muddies the 1% story. (Round 3's option
text called them colorful, which was wrong.)

**Why does Uniform still read the alias entry?** It keeps `SelectLight` flat, one read per NEE, and only the
"before" image pays for it.

## Verification

Spectral, 960 by 540, 16 bounces.

| Check | Result |
|---|---|
| Alias round trip, probabilities rebuilt from the entries | worst error $6 \times 10^{-7}$ at $N$ = 1000; the 0.5 / 0.3 / 0.2 example exact |
| Light table, one light | $P = 1$, entry `{1, 0}` |
| Lamp and nine LEDs at 1% | 0.8290 and 0.0190 each, sum 1; a shape with zero emission stays out |
| ManyLights | lamp 0.8444, each LED 0.0194; each LED's power exactly 1% of the lamp's |
| Cornell RGB, Cornell spectral, ColorChecker at 16 samples | byte-identical to cp-37 in both Power and Uniform |
| ManyLights at 64 samples, relMSE and RMSE against a 2048-sample reference | 0.0240 and 0.0286 Uniform, 0.0032 and 0.0157 Power: **7.4 times less relMSE** |
| ManyLights at 1024 samples, Uniform over Power | whole image 1.0000 / 1.0000 / 1.0001, 48 blocks 0.993 to 1.003 |
| Same, each against the reference | Power 0.999 to 1.001, Uniform 0.994 to 1.002 per block |
| Both furnaces | mean off by 0.00002 and 0.00018, unchanged from cp-37 |

**Noise.** The relMSE drops 7.4 times while the RMSE drops only 1.8 times. RMSE is in absolute units, so it is
dominated by the brightest pixels: the lamp, the LEDs and the ceiling near them, which depth 0 and nearby walls light
directly whichever light is picked. relMSE weighs every pixel by its own brightness, and the dim walls and floor that
only see the lamp through NEE are where Uniform wasted 8 of every 9 shadow rays. The reference was rendered with
Power, so its first 64 samples are the Power render's own, which makes the Power number about 3% optimistic. That
doesn't change the picture.

**Unbiased.** Uniform and Power agree to 0.01% over the image and within 0.7% in every block, the spread two
1024-sample renders have from noise alone. The Power blocks sit even closer to the reference since they share its
first 1024 samples.

**Cost.** 1024 samples took 100 s with Uniform and 105 s with Power, measured as wall clock through the editor, which
is too coarse to call the alias read's cost. It is one extra read per NEE either way, since Uniform reads the entry
too.

## Problems hit and fixes

- Round 3's option text promised colorful LEDs, but all nine CIE LED illuminants are whites. The scene keeps them.

## Shots to capture

- [ ] ManyLights at 16 samples, Uniform against Power in a wipe.
- [ ] The alias table for the lamp and eight LEDs drawn as nine columns, eight of them topped up by the lamp.

## Explainers to build (Manim)

- Nine bars of probability, scaled to an average height of 1, then the short ones topped up from the tall one until
  every column is full.
- One $u$ falling into a column, its remainder comparing against the threshold line.
- A dartboard of shadow rays, 8 of 9 hitting LEDs under Uniform, most hitting the lamp under Power.
