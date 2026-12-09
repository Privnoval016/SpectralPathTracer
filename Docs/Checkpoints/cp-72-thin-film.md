# cp-72-thin-film

Goal. Soap bubbles: colors from interference between a film's two faces, the first wave effect in the renderer. This
checkpoint merges cp-72 (the thin film) and cp-73 (the soap bubble), since a film is hard to show without the bubble. It
starts Ch10.

## What changed

1. **`MaterialType.ThinFilm`** (4), a new delta material.
2. **`ThinFilmSurface`**: a free-standing film with air on both sides. Its fields:
   - `FilmIndex` (1.33, soapy water);
   - `TopThickness` (200 nm);
   - `Drainage` (700 nm more at the bottom);
   - `Swirl` (plus or minus 150 nm).
   They are packed into `SurfaceParams`.
3. **`Bsdf.hlsl`** gained:
   - `FilmReflectance` and `AiryReflectance`, the interference formula;
   - `FilmThickness`, `SwirlNoise` and `SphereDirection`, the thickness pattern;
   - `SampleThinFilm`, which reflects or passes straight through.
4. **`RGB_WAVELENGTHS`** in `Common.hlsl`: the 612, 549 and 465 nm that RGB mode uses for any wavelength-dependent physics.
   Fog's `FogLaneScale` now uses it too.
5. **`Materials/Waves/SoapFilm`** and **`Scenes/Showcases/Waves/SoapBubble.unity`**: a 10 cm bubble in a dark studio, with an
   overhead softbox and a large softbox behind the camera for it to reflect.

## Free or built?

- **Interference colors** are tier 4. Rays have no phase, so the film's reflections were summed analytically into $R(\lambda)$
  and written into a custom BSDF.
- **Spectral still matters.** Given that BSDF, a thick film turning white is free from spectral transport. RGB's three fixed
  wavelengths never average out, so RGB paints stripes that aren't there.

## The math

### Where the colors come from

Light reflects off the film's front, and also off its back after crossing the film. The second wave travels an extra
$2 n d \cos\theta_t$. The front reflection (air into water) flips the wave by half a cycle, and the back one (water into
air) doesn't. So a wavelength is reflected strongly when $2 n d \cos\theta_t = (m + \frac{1}{2})\lambda$ and cancels when
$2 n d \cos\theta_t = m\lambda$.

Example: a 300 nm film, seen head-on, has $2nd = 798$ nm. It reflects most at $798/1.5 = 532$ nm (green) and cancels at
$798/2 = 399$ nm (violet).

### Airy's formula

Summing every bounce inside the film, not just the first two, gives

$$R = \left|\frac{r_1 + r_2 e^{i\delta}}{1 + r_1 r_2 e^{i\delta}}\right|^2, \qquad \delta = \frac{4\pi n d \cos\theta_t}{\lambda}$$

With air on both sides, $r_2 = -r_1 = -r$, and it becomes real arithmetic:

$$R = \frac{2r^2(1 - \cos\delta)}{1 - 2r^2\cos\delta + r^4}$$

It is computed for the s and p polarizations separately, each with its own Fresnel amplitude, and averaged.

### The limits

| Film | $R$ | Why |
|---|---|---|
| $d = 0$ | 0 at every wavelength | The two faces' reflections are equal and opposite. Real bubbles show this black film right before popping. |
| Very thick | $\frac{2r^2}{1 + r^2} \approx 3.9\%$ on average | The bands crowd together, so the average is two surfaces reflecting without interference. The film looks white. |

### Sampling

The film is a delta surface with two branches:
- **Reflect**, the mirror direction.
- **Pass straight through.** Air is on both sides, so nothing bends and no $\eta^2$ applies.

Every wavelength lane leaves the same way in either branch, so no lane has to be dropped (unlike dispersive glass). The
branch is picked with the lanes' mean reflectance $\bar R$. Each lane is then weighted by its own share:
- $R_k/\bar R$ when it reflects;
- $(1 - R_k)/(1 - \bar R)$ when it passes through.

Both weights stay bounded.

### The thickness pattern

$$d = d_{top} + D \cdot \tfrac{1}{2}(1 - n_y) + S \cdot \text{swirl}(\hat p)$$

- $n_y$ is the outward normal's world $y$, so the film thickens toward the bottom where the liquid drains.
- $\hat p$ is the direction from the sphere's center in its local space. It is rebuilt from the sphere's longitude and
  latitude texture coordinates, the inverse of `ObjectUv`. That makes the swirl seamless, and it turns with the sphere while
  the drainage stays at the bottom.
- The swirl is a product of sines with the input warped twice by more sines, a cheap pattern that looks like eddies.

## Decisions

**[Learn] Why does a soap film show bands of color?** Two reflections interfere (right answer). The learner picked
"diffraction off the surface".
- **Interference:** the back reflection's extra path puts each wavelength in or out of step with the front one, depending on
  thickness. The bands are a contour map of the film.
- *Diffraction* needs regular structure about a wavelength apart across the surface, like a CD's grooves. A film is smooth.
  Diffraction colors also shift sharply with viewing angle, while a bubble's follow its thickness.
- *Dispersion*: water's index varies only from 1.331 to 1.343, and a parallel-sided film undoes any bending.
- *Dye*: soap is clear, and absorption would tint the whole bubble, not paint bands.

**[Learn] What does a film under 10 nm look like?** Black (right answer). The learner picked "like plain glass".
- **Black:** the half-cycle flip at the front face makes the two reflections cancel as the path difference goes to zero.
- *Like plain glass*: two surfaces whose reflections cancel reflect less than one surface, not the same.
- *Bright white* is what would happen without the flip.
- *Deep violet*: as a film thins, its colors end in gray and then black, not violet.

**[Decide] How should the thickness vary?** Gravity plus swirl noise (recommended, chosen). It's all math, and turning the
bubble drifts the swirl for an animated shot.
- *A thickness texture*: more control, but static and more setup.
- *Uniform thickness*: clean color sweeps, but it doesn't look like a bubble.

**[Decide] What should the material cover?** A free-standing film only (recommended, chosen).
- *A coating on glass* (anti-reflection, oil on a puddle) needs the film between two different media. It goes on the deferred
  list to save time for gratings and Ch11.

### Decisions made without asking

- **The branch is picked by the lanes' mean reflectance**, not the hero's. All lanes go the same way, so none needs dropping,
  and the weights stay bounded.
- **RGB mode evaluates the film at 612, 549 and 465 nm**, the same wavelengths fog uses, now shared as `RGB_WAVELENGTHS`.
  That's the honest "three-wavelength renderer" for the comparison.
- **The swirl comes from the sphere's texture coordinates.** `SampleBsdf` already receives them, so no new data had to
  travel to the BSDF. On non-sphere shapes the swirl still works but follows that shape's mapping.
- **The film still flips the path's in-glass flag** when crossed. Entering and leaving a bubble flips it twice, so only fog
  placed inside glass and inside a bubble would notice.
- **Default thicknesses:** 200 nm at the top, 900 nm at the bottom, plus or minus 150 nm of swirl. That spans first- to
  third-order colors, the range real bubbles show before the bottom washes out.
- **A dark studio.** A film reflects about 4%, and the background shows through it. Bright softboxes reflected against a
  black background let the colors read.
- **The front softbox was flipped** after the first render showed no reflection. A quad emits from one side only.

## Problems hit

- **The front softbox faced away** from the bubble in the first render, so only the overhead one showed. Flipped.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console after a rendered frame | clean |
| $R$ at $d = 0$, 380 to 780 nm (Python twin of the shader) | 0.0 everywhere |
| Mean $R$ of a 50 $\mu$m film over 380 to 780 nm | 0.0393, the incoherent $\frac{2r^2}{1 + r^2} = 0.0393$ |
| 300 nm film, head-on | brightest at 532 nm ($R$ 0.077), zero at 399 nm |
| $d = 0$ at 80 degrees | 0.0 |
| SoapBubble spectral and RGB, 1024 samples, 1920 by 1080 | 94 s each |
| Drainage 3000 nm | spectral turns white below the top, RGB keeps saturated stripes |

Stills: `Recordings/Stills/soap-bubble-spectral.png`, `soap-bubble-rgb.png`, `thick-film-spectral.png` and
`thick-film-rgb.png`.

The baselines weren't rerun. The only change to existing shading is `FogLaneScale` reading the same four numbers from a
constant, and no baseline scene has fog.

## Shots to capture

- [ ] The bubble turning slowly, its swirls drifting.
- [ ] Drainage dragged from 700 to 3000 nm in split screen: spectral washing out to white, RGB keeping its stripes. A live
      demo candidate.
- [ ] TopThickness dragged to 0: the top going black.

## Explainers to build (Manim)

- Two waves leaving a film, the back one delayed by $2nd\cos\theta_t$, adding or cancelling as $d$ changes.
- $R(\lambda)$ for 300 nm, 900 nm and 3 $\mu$m films: one broad hump, several, then a comb that averages to a flat 4%.
- The same comb sampled at three RGB wavelengths, landing on arbitrary peaks and troughs.
