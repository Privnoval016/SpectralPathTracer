# cp-54-beam-emitters

Goal. A collimated beam: light that leaves a rectangular aperture in exactly one direction, like a laser or the parallel beam
of a textbook prism experiment. Camera paths can never find it by bouncing, so NEE handles it exactly, and light paths
leave along it. The check is analytic: a beam on a white floor must light its footprint at exactly
$\frac{\rho}{\pi} E\cos\theta$, path traced and light traced.

Scene `Furnaces/BeamFloor.unity`: one 50% floor under a black sky, and a 0.4 by 0.2 m beam of irradiance 1, 1 m above it,
tilted 30 degrees.

This checkpoint ran at the new pace the learner asked for in the deadline week: the code is written right after the
questions are explained, and everything is still recorded here.

## What changed

1. **The beam shape.** `LightShape.Beam`: the unit square in its local XY plane, lit along local $+z$ only. `GpuLight` gains
   `MaterialIndex`, padded to 96 bytes, so a light's emission no longer needs an object. Every light now reads its emission
   through `MaterialIndex`, and shape lamps render byte-identically.
2. **NEE** (`Lights.hlsl`, `NextEvent.hlsl`). `SampleBeam` follows the shaded point back along the beam to the aperture's plane.
   It returns pdf 1 when the point lies inside the beam and 0 otherwise, and NEE skips a sample with no pdf. `LightSample`
   carries `MaterialIndex` in place of `ObjectIndex`.
3. **Light paths.** `SampleLightEmission` starts a beam's path from a uniform aperture point, along the beam, with
   $\beta_0 = EA/P$, and flags it `Delta`. GenerateLight doesn't connect a delta light's own vertex to the camera.
4. **The component.**
   - `BeamEmitter`: `[ExecuteAlways]`, the aperture's `Size`, and requires an `Emitter`, whose `Strength` becomes the beam's irradiance.
   - `Emitter` no longer requires a `TracedShape`.
   - Beams are registered in `TracedRegistry.Beams` and tracked by `SceneChanges`.
   - Each beam gets its own material entry (`MaterialTable.IndexFor(beam)`) and a light record with power $EA$ (`LightTable.Add(beam, ...)`).
   - Beams are counted in the wavelength distribution (`WavelengthTable.AddEmission`).
   - `BeamGizmos` draws the aperture and five parallel rays.

## The math

### A delta in direction

A beam's radiance is a delta around its direction $\omega_b$. What it has finite is irradiance $E$, its light per area
across the beam. A sampled bounce draws a continuous direction and hits $-\omega_b$ exactly with probability 0, so camera
paths never see a beam, even looking straight into its aperture.

### NEE with a fixed direction

At a point $x$ inside the beam, the incoming direction is fixed, so there is no direction to sample and no pdf to divide by.
The delta in the light and the delta in the "sampling" cancel to

$$L_r = f(\omega_o, -\omega_b)\, E \cos\theta_x / P .$$

In code: the light sample's pdf is 1, its normal is $\omega_b$ (so `cosLight` is 1), and its emission is $E$. The existing
`throughput * f * emitted * cosSurface / pdf` then computes exactly this. The point counts only when its projection back along
the beam lands inside the aperture and lies ahead of it.

### Leaving a beam

A uniform aperture point (pdf $1/A$) and the beam's pick ($P$) give

$$\beta_0 = \frac{E}{P \cdot \frac{1}{A}} = \frac{EA}{P} = \frac{\Phi}{P},$$

the same power-over-pick rule as cp-52's lamps, without the $\pi$, which came from integrating a diffuse lamp's cosine over a
hemisphere a beam doesn't have. The alias table weighs a beam by $EA$. A beam's own vertex can't connect to a point camera,
since its light travels only along $\omega_b$.

### The check

The floor, of albedo $\rho = 0.5$, is lit only by the beam (a lone plane gets no bounce light), at $\theta = 30^\circ$:

$$L = \frac{\rho}{\pi} E\cos\theta = \frac{0.5}{\pi} \cdot 1 \cdot 0.8660 = 0.13783 .$$

## Free or built?
- **Collimated beams** are tier 4. A beam is a delta in direction, so camera bounces never hit it. We built exact NEE for it and beam light paths.

## Decisions

**[Learn] How often does a floor bounce find the beam?** Never. The answer given was often, for a narrow beam. But narrow is the
beam's cross-section, not its angular spread. Every beam is a delta in direction, and a narrow one is even harder, since a
bounce would have to point exactly up the beam and through a small aperture. Treating it like a quad lamp ignores that it
sends nothing in most directions. Being inside the beam doesn't make every bounce find it.

**[Learn] What does NEE add inside the beam?** $fE\cos\theta/P$. Right. $fL\cos\theta/(Pp_\omega)$ is $\infty/\infty$ for a delta.
$E/P$ is the light arriving, before the surface reflects any of it. And skipping delta lights would throw away the best case
for NEE: the direction is known exactly, so there's no direction noise at all.

**[Learn] A light path's starting throughput from a beam?** $EA/P$. The answer given was $E/P$, which drops the point pdf: it's
power per area, not power, so a beam twice as wide would put half the light into each path. $E\pi A/P$ borrows a diffuse
lamp's hemisphere, and $EA$ forgets the pick.

**[Decide] Scope?** The collimated beam only (recommended). The prism demo and the laser need it. A spot light, a point with a
cone (delta position), goes to the Deferred list. Doing both would mean two NEE cases, two light path starts and a second
check, and a spot fans its colors through a prism the way cp-50's slit lamp did.

**Decisions made without asking, recorded for the video:**

- **The new pace.** From this checkpoint on, each round's code is written right after its questions are explained, at the
  learner's request, with everything still recorded here.
- **Emission through `MaterialIndex`.** A beam has no object, so lights point at their material entry directly. Shape lamps
  use the same entry as before, and their images are byte-identical.
- **The beam reuses `Emitter`**, so every spectrum kind works: color, measured, blackbody, and lines (a laser). That meant
  removing `Emitter`'s requirement of a shape. The learner's comment on `Emitter` ("overrides the emission of the shape's
  material, on a component so Timeline can animate it") is kept unchanged, though on a beam the component gives the beam its
  light rather than overriding a material.
- **`Strength` means irradiance on a beam** (light per area across it) and radiance on a shape.
- **The aperture is the quad's unit square**, so `LightAreaPoint` picks points the same way for quads and beams.
- **NEE signals a miss with pdf 0** and requires a positive pdf. Area lights always have one where they count, so nothing
  else changes.
- **Beams count in the wavelength distribution** alongside emissive shapes, so a line-spectrum laser draws wavelengths near
  its line.
- **A field comment changed.** `GpuLight.ObjectIndex` now reads "the object this light is, for its normal, or -1 for a
  beam", since its material is now `MaterialIndex`.
- **The check scene is a fixture** in `Scenes/Furnaces/`, built from `FurnacePlanes`.

## Problems hit

- **Headers didn't regenerate.** "Generate Shader Includes" ran while the editor was still reloading after a compile and
  silently did nothing. The kernels then failed on `LIGHTSHAPE_BEAM`, and URP looped on the Blitter error. Regenerating once
  the editor was idle, reimporting, rebuilding the feature, and a cleanup (the error was present this time) fixed it.
- **The beam didn't register.** `BeamEmitter` had no `[ExecuteAlways]`, so its `OnEnable` never ran in Edit Mode. Every traced
  component has it.

## Verification

| Check | Result |
|---|---|
| Compile, 13 kernel files | no messages |
| Cornell spectral and RGB, ColorChecker, emission via `MaterialIndex` | byte-identical to cp-51 |
| Light furnace | passes |
| Cornell light tracing against path tracing, 256 samples | 1.0000; blocks within 0.3% |
| BeamFloor spectral, 512 samples, footprint interior (10,375 px), path traced (NEE) | 0.13784, 0.13783, 0.13783 |
| The same, light traced | 0.13783 in every channel |
| Expected, $\frac{0.5}{\pi}\cos 30^\circ$ | 0.13783 |
| Console | empty |

Both estimators hit the analytic value to 5 decimals. NEE's is exact by construction, with no direction noise. Light
tracing's is an average over millions of beam paths. Not yet tested: a lines-kind beam, which would check the wavelength
distribution's beam term.

## Shots to capture

- [ ] BeamFloor: the footprint, sharp edged and flat, from path tracing alone, which reaches the beam only through NEE.
- [ ] Looking straight into the aperture: nothing, since a camera ray can't find a delta.

## Explainers to build (Manim)

- A floor point firing cosine bounces at a beam, every one missing its single direction.
- A beam's parallel rays against a lamp's spray, with $\beta_0 = EA/P$ beside $L_e\pi A/P$.
