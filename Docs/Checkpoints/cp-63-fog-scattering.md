# cp-63-fog-scattering

Goal. Fog that scatters light, so a beam glows in haze and a room fills with soft light, in every strategy at once. This
checkpoint also does the roadmap's cp-65 (media in BDPT), because the learner chose to give light paths, joins and MIS their
fog vertices now. Spectral fog ($\sigma(\lambda)$, cp-64) is next.

## What changed

1. **`FogVolume` gained Albedo and Anisotropy** (default 0.9 and 0.5), stored in `GpuVolume`'s former padding.
   FogBeamFloor's slab keeps albedo 0 so it stays an absorbing check.
2. **Free flight** (`SampleScatter` in `Media.hlsl`). Every camera and light segment samples where fog first scatters it.
   Each volume draws its own exponential distance, and the earliest one wins. Absorption stays analytic (`Attenuation` with
   absorption only).
3. **Henyey-Greenstein** (`HenyeyGreenstein`, `SampleHenyeyGreenstein`).
4. **`Paths/Scatterer.hlsl`**: one description for any vertex that redirects light, a surface (BSDF) or a point in fog (phase
   function). NEE, light tracing's camera connections, joins and the MIS recursion all use it for both.
5. **Shade**: a fog point gets NEE and a bounce like a surface, through a shared `ScatterOnward`.
6. **ShadeLight**: light paths scatter in fog and store fog vertices (`LightVertexFlags.InFog`, with the volume in
   `ObjectIndex`) that connect to the camera and join camera vertices.
7. **Join**: either end can be in fog. It replays Shade's free-flight draw (the same random numbers), so it finds the same
   camera vertex.
8. **Scenes**:
   - `Furnaces/FogFurnace.unity`: a fog sphere in the white furnace sky.
   - `FogCornell.unity`: the Cornell box filled with haze.
   - `PrismFog.unity`: PrismBeam in haze.

## The math

### Free flight

Scattering events along a ray arrive at rate $\sigma_s$, so the distance to the first one is exponential:

$$p(t) = \sigma_s e^{-\sigma_s t}, \qquad t = -\frac{\ln(1-u)}{\sigma_s}, \qquad \langle t \rangle = \frac{1}{\sigma_s} .$$

The mean free path at $\sigma_s = 0.5$ per meter is 2 m.

**Several volumes.** Each one's events are an independent process with its own rate inside its own interval, so the first
event overall is the earliest of each volume's first:

$$t_i = t_{0,i} - \frac{\ln(1-u_i)}{\sigma_{s,i}}, \qquad t = \min_i t_i \quad (\text{only } t_i < t_{1,i} \text{ count}).$$

That's exact where volumes overlap too, since the rates add.

### The weight of a scattering

The light that scatters at $t$ is what reaches $t$ times the scattering density there, $e^{-\sigma_t t}\sigma_s$. Divided by
the pdf we sampled $t$ with:

$$\frac{e^{-\sigma_t t}\,\sigma_s}{\sigma_s e^{-\sigma_s t}} = e^{-\sigma_a t}, \qquad \sigma_a = \sigma_t - \sigma_s .$$

Getting through to the surface at $d$ has probability $e^{-\sigma_s d}$, against $e^{-\sigma_t d}$ in the physics, so the
factor there is $e^{-\sigma_a d}$ too. Scattering is sampled and absorption applied. Fog that only scatters loses nothing,
and fog that only absorbs never scatters, which is exactly cp-62.

### Henyey-Greenstein

$$p(\cos\theta) = \frac{1}{4\pi}\,\frac{1 - g^2}{(1 + g^2 - 2g\cos\theta)^{3/2}}, \qquad g = \langle\cos\theta\rangle ,$$

with $\theta$ the turn between the arriving and leaving directions of travel. It integrates to 1 over the sphere, so it
redirects without absorbing, and it's sampled exactly (inverse CDF), so the bounce's weight is 1. Haze has $g \approx 0.8$,
mostly forward.

### Fog points as path vertices

A fog vertex works like a surface vertex with three differences, all inside `Scatterer`:

| | Surface | Fog |
|---|---|---|
| Scattering value | BSDF $f$ | phase $p$ |
| Cosine in the geometry term | $\lvert\cos\theta\rvert$ | 1, no surface to tilt |
| Ray origin | stepped off the surface | the point itself |

So NEE from fog adds $\beta\, p\, L_e\, T / p_{light}$ with no cosine at the fog end. A light vertex in fog connects to the
camera with $\beta\, p\, \cos\theta_c W_e T / d^2$. A join's $G$ keeps only the surface ends' cosines.

### MIS with fog

The recursion treats a fog vertex as a vertex with cosine 1, the phase pdf as its direction pdf, and the same phase pdf
for the reverse direction ($p_{HG}$ depends only on the turn angle). Like pbrt's BDPT, the weights leave out the free-flight
distance pdfs. Each strategy computes its weights from the same set of pdfs, so the weights still sum to 1 per path and the
image stays unbiased. Only the noise could be a little worse than with exact pdfs.

## Free or built?
- **God rays and beam glow in haze** need fog volumes and free-flight sampling, so they are tier 4. We built the scattering, and it works in every strategy.
- **Light reaching hazy beams** is tier 4 noise machinery. Only light paths and joins find a beam's glow with little noise.

## Decisions

**[Learn] At $\sigma_s = 0.5$ per meter, how far before scattering on average?** 2 m (right). It's the exponential
distribution's mean, $1/\sigma_s$. Sampling inverts $e^{-\sigma_s t}$, Beer-Lambert again.
- *1 m* reads $\sigma_s$ as "half per meter", cp-62's slip.
- *0.5 m* has the units upside down.
- *$e^{-0.5}$* is a survival fraction, not a distance.

**[Learn] Sampling $t$ by $\sigma_s e^{-\sigma_s t}$ with absorption exact: the factor at a scattering?** $e^{-\sigma_a t}$.
The answer given was $e^{-\sigma_t t}$.
- *Why $e^{-\sigma_a t}$:* the estimator divides by the pdf, and the scattering part cancels, leaving absorption.
- *$e^{-\sigma_t t}$* forgets the division. Early scatterings are chosen more often, and counting their full attenuation
  dims the glow twice.
- *The albedo* is the weight of a different design that samples with $\sigma_t$.
- *Nothing* forgets absorption.

**[Learn] What does $g \approx 0.8$ mean?** Mostly forward. The answer given was 80% absorbed.
- *Why forward:* $g$ is the mean cosine of the turn. Most light keeps going almost straight, so a beam glows most seen nearly
  end-on.
- *Absorbed*: that's the albedo's job. The phase function integrates to 1 and never absorbs.
- *Backward* is $g < 0$.
- *Isotropic* is $g = 0$.

**[Decide] Which modes scatter now?** Every mode (the learner's choice, against the recommended path-tracing-first).
- It's one bigger step, so the rainbow fan behind a prism can glow now. Only light paths reach it through the glass.
- It merges the roadmap's cp-65.
- The recommendation was path tracing now and the rest in cp-65, for a smaller step.

**Decisions made without asking, recorded for the video:**

- **Scattering sampled, absorption analytic** (splitting $\sigma_t$), rather than sampling $\sigma_t$ and weighting by the
  albedo. Absorbing fog stays exactly cp-62, and fog that only scatters loses no energy.
- **An exponential race between volumes**, one random number per volume in its own sampler bits
  (`dimension | volume << 16`), rather than marching sorted intervals. It's exact for overlapping volumes and needs no
  sorting.
- **`Scatterer`** rather than surface and fog branches in five places. NEE, camera connections, joins and the MIS updates
  are written once.
- **The join replays the free-flight draw** instead of storing the camera vertex. It's the same random number, so it gives
  the same point.
- **MIS without distance pdfs**, as pbrt's BDPT does: still unbiased, simpler.
- **Defaults: albedo 0.9, $g$ 0.5.** FogBeamFloor's scene file sets albedo 0 explicitly to stay an absorbing check.
- **A fog vertex counts as a bounce**, so Max Bounces limits fog and surfaces together.

## Problems hit

- **"Kernel at index (0) is invalid" on Shade, ShadeLight and Join.** HLSL can't choose between two structs with `?:`
  (`inFog ? FogScatterer(...) : SurfaceScatterer(...)`, and the same for rays). The compiler at import reported nothing, and
  only Metal's runtime compile showed it. The fix spells the choice out with `if`, plus a `LeavingRay` helper. The failed
  kernels then left URP in its "Blitter is already initialized" loop, cleared with `Blitter.Cleanup()` as before.
- **A division by zero warning** in Henyey-Greenstein's inverse CDF, which divides by $g$. Surfaces pass $g = 0$ even though
  their result is discarded. A guarded $g$ fixed it.
- **The editor stopped answering for several minutes** while Metal compiled the changed kernels. Waiting it out worked.
- **The fog furnace can't prove scattering happens.** Fog that only scatters, in a uniform white sky, reads 1 whether it
  scatters or not. It proves energy conservation, and the strategy agreement in FogCornell is what tests scattering.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console | clean |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| Light furnace | passes, the same numbers |
| MirrorBox BDPT, Light Tracing | 2 and 3 pixels off by one 8-bit level (float rounding in the restructured kernels) |
| FogBeamFloor (albedo 0), path tracing | bit-identical to cp-62 |
| FogBeamFloor, light tracing and BDPT | 0.99998 of the closed form, as in cp-62; 30 to 42 values off by at most $2.4\times10^{-4}$ (splat rounding) |
| FogFurnace (albedo 1, $g$ 0.5, optical radius 2, 64 bounces), path tracing and BDPT | mean 1.0000, every pixel 0.999 to 1.002 |
| FogCornell ($\sigma_t$ 1.5, albedo 0.9, $g$ 0.3), 512 samples, light tracing over path tracing | 1.0007, blocks 0.981 to 1.008 |
| The same, BDPT over path tracing | 1.0007, blocks 0.982 to 1.008 |
| Path tracing 512 over path tracing 2048 (the reference's own noise) | blocks 0.980 to 1.017 |
| BDPT 512 over path tracing 2048 | 1.0013, blocks 0.988 to 1.005 |

FogCornell took 49 s for path tracing, 30 s for light tracing and 48 s for BDPT at 512 samples. PrismFog (BDPT, 256 samples,
24 s) shows the rainbow on the screen through the haze, and at exposure +4 the haze lit by the room.

## Shots to capture

- [ ] `fog-cornell-bdpt.png`: the hazy Cornell box with the glow around the lamp.
- [ ] PrismFog tuned for the album shot (black room, stronger beam): the white beam and the rainbow fan glowing in haze.
- [ ] Anisotropy sweep: the same beam from the side at $g$ = 0, 0.5, 0.9.

## Explainers to build (Manim)

- Free flight: a ray stepping into fog, the exponential distance drawn, the scattering point, the new direction from the
  HG lobe.
- Three volumes racing their exponential clocks, the earliest one winning.
- HG lobes for $g$ = 0, 0.5, 0.9.
