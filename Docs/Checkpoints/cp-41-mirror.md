# cp-41-mirror

Goal. The second material, and the first delta BSDF: a perfect mirror that sends each ray in exactly one direction.
It breaks two assumptions from Ch5, that NEE can light any surface and that a shadow ray always covers the next
vertex's lamp, so both get an exception.

Scenes. `MirrorBox.unity` is the Cornell box with the tall block swapped for a 10 cm mirror ball.
`Furnaces/FurnaceMirror.unity` is the white furnace with a mirror sphere, which has to come out exactly 1.

## What changed

1. **Surfaces.** `SpectralMaterial` has a `[SerializeReference] Surface`. A surface describes how the material
   scatters and packs its own part of the GPU entry (`Surface.Pack(ref GpuMaterial)`). `LambertSurface` and
   `MirrorSurface` exist so far. An empty surface means Lambert (`SpectralMaterial.Scattering`), so no existing asset
   changed. `SubclassPickerDrawer` gives the field a dropdown, since Unity stores such a field but has no way to create
   one in the inspector.
2. **`MaterialTable` split.** The emission code moved to `EmissionResolver` and the spectrum and line tables to
   `SpectrumPool`, verbatim. `MaterialTable` went from 360 to 242 lines, and calls `surface.Pack` instead of hardcoding
   Lambert.
3. **`Bsdf.hlsl`.** `IsDelta(material)` answers per material type. `SampleBsdf` dispatches to `SampleLambert` (the
   old body) or `SampleMirror`, and `EvalBsdf` and `PdfBsdf` return 0 for a delta.
4. **`Shade.compute`.** NEE is skipped at a delta vertex, so the `SampledLights` flag it just cleared stays off and
   the next hit counts its light. `SampleBsdf` gets the incoming direction.

## The math

### A mirror's BSDF is a delta

The light leaving a point is $\int f\,L_i\cos\theta\,d\omega_i$. A mirror sends everything along the one direction
$\omega_r$, a set of zero solid angle, so no finite $f$ can do it. It takes a Dirac delta, zero everywhere but at one
point and integrating to 1:

$$f(\omega_o, \omega_i) = R\,\frac{\delta(\omega_i - \omega_r)}{\cos\theta_i}, \qquad \int_{H^2} f\cos\theta_i\,d\omega_i = R .$$

The $1/\cos$ makes a mirror reflect exactly $R$ at every angle, so a glancing mirror is no darker than a head-on one.

### The bounce weight

Sampling $\omega_r$ with the same delta as the pdf cancels both,

$$\frac{f\cos\theta}{p} = \frac{R\,\delta/\cos\theta \cdot \cos\theta}{\delta} = R ,$$

so `SampleMirror` returns weight $R$ (the material's reflectance, the same fields as an albedo) and pdf 1, the chance
that the one direction is the one picked.

### The reflected direction

For a ray travelling along $d$ toward a surface whose normal $n$ faces it,

$$r = d - 2(d \cdot n)\,n ,$$

which keeps the tangent part and flips the normal part. It is HLSL's `reflect(d, n)`. The textbook
$2(\omega_o\cdot n)n - \omega_o$ uses $\omega_o$ pointing away from the surface, $\omega_o = -d$, and is the same
formula.

### NEE and suppression

NEE picks a light point first and asks $f$ about that direction. A continuous random point lands on the mirror's one
direction with probability 0, so `EvalBsdf` returns 0 and the shadow ray carries nothing. Skipping it is unbiased and
saves the ray.

cp-37's suppression skipped a table light's emission when the previous vertex did NEE, because that NEE already
counted the light. At a mirror it counted nothing, so the bounce is the only technique that can find the lamp. A
mirror vertex therefore leaves `SampledLights` off, and the next hit counts the lamp like depth 0 does. Without this,
the lamp's reflection in a mirror would be black.

## Free or built?
- **Mirror reflection** is tier 1. Any path tracer follows the law of reflection, and the mirror BSDF only sends each ray one way.
- **The mirror ball's caustic speckle on the walls** is tier 1 physics that path tracing finds only by luck. Making it clean needs the tier 4 light tracing of cp-53.

## Decisions

**[Learn] Why can't a mirror be an ordinary $f$?** Its light all leaves in one direction. Right. One direction has zero
solid angle, so any finite $f$ reflects nothing, and it takes a delta. A mirror with $R \le 1$ conserves energy
exactly, the law of reflection doesn't depend on wavelength (refraction does, cp-46), and a mirror does have a
reflectance, its color.

**[Learn] What is the bounce weight?** $R$. Right. The deltas cancel and the $1/\cos$ in $f$ cancels the estimator's
$\cos$. $R/\pi$ is Lambert's $f$, $R\cos\theta$ would darken toward grazing, and $R/\cos\theta$ would blow up there.

**[Learn] What does NEE contribute at a mirror?** Zero, almost surely. Right. The light point lands on the one
reflected direction with probability 0. The reflection is real, but only the mirror's own bounce finds it, nothing is
counted twice, and a delta is never negative.

**[Learn] The mirror's bounce hits the lamp. Count it?** Yes. Right. Skipping it would make the lamp's reflection
black, since nothing else counts it. Half would lose half of it, and cone sampling doesn't help, since a sampled
direction still misses the mirror's one direction with probability 1.

**[Decide] How does a material say it is a mirror?** A surface strategy object, `[SerializeReference] Surface`. It keeps
how a material scatters separate from what it emits and its color, every surface packs its own GPU fields, and no
existing asset needed migrating. It needs a small type picker, since Unity serializes such a field but its inspector
can't create one (only third-party pickers exist). A `MirrorMaterial` subclass would need no drawer, but every later
material would inherit every base field and a material's type would be fixed per asset. An enum on `SpectralMaterial`
would pile every material's parameters onto one class.

**[Decide] What sets a mirror's reflectance?** The same albedo fields, so a tinted or measured mirror works in RGB and
spectral mode with no new fields. Always 1 would allow no colored mirrors before cp-45, and a separate tint would be a
second field meaning the same thing.

**[Learn] Which direction does the ray leave in?** $d - 2(d\cdot n)n$. The answer given was $2(d\cdot n)n - d$, the
textbook form for a direction pointing away from the surface. With our rays' direction of travel it gives $-r$: a ray
going right and down off a floor, $(0.707, -0.707, 0)$, would leave going left and into the floor. A follow-up check,
straight down onto a floor tilted to $n = (0.6, 0.8, 0)$, was answered right: $(0.96, 0.28, 0)$.

**[Decide] How does Shade know a vertex is a delta?** `IsDelta(material)` in `Bsdf.hlsl`, asked before NEE. It keeps
every material branch in one file, and glass will just answer true. A flag on the BSDF sample comes too late, since
NEE runs before the bounce is sampled, and testing the type in Shade is the type switch the cp-37 review banned.

**Why pdf 1 for the mirror?** The weight already is $R$ and nothing divides by the pdf today. 1 is the probability of
picking the one direction, pbrt's convention, and `PdfBsdf` returns 0 for directions it didn't sample.

**Why a mirror ball in the Cornell box?** It shows both exceptions at once: the lamp's reflection in the ball needs
suppression lifted, and the room reflected in it is found only by bounces.

## Verification

| Check | Result |
|---|---|
| Material refactor: Cornell spectral and RGB, ColorChecker, SodiumBox, BlackbodySweep at 16 samples | byte-identical to the code before it |
| Mirror in the shaders: Cornell spectral and RGB, ColorChecker | byte-identical |
| Mirror furnace, RGB | every pixel exactly 1.00000 |
| Mirror furnace, spectral | mean off by 0.00002, the same numbers as the white furnace |
| White and two-plane furnaces | unchanged |
| MirrorBox, broken build (NEE and the flag at the mirror) | the lamp's reflection in the ball is gone |

**The noise around the ball.** The correct render is speckled on the walls and floor near the ball, and the broken one
is smoother. The speckle is real light: a wall point's bounce hits the ball, reflects and reaches the lamp, light the
ball focuses onto the room (a caustic). Only that lucky chain of bounces finds it, since NEE at the wall can't aim
through the mirror, so it arrives rarely and bright. The broken build is smoother only because it throws that light
away. Caustics are what Ch7's light tracing is for.

## Problems hit and fixes

- The first mirror furnace failed, a flat 0.604 over the whole sphere. The path inspector showed two paths at the same
  spot bouncing in different random directions with weight 0.6038, the default material (0.8 albedo, 0.6038 linear):
  the scene script had assigned the new material from an object that copying the scene reloaded, so the reference
  saved as null. Loading the asset by path before assigning fixed it, and the furnace came out exactly 1.
- The first spectral Cornell capture during the refactor check differed, but it was the old code's first frame after
  the stash recompile. The new code matched cp-39 byte for byte twice.

## Shots to capture

- [ ] MirrorBox at 512 samples, then the broken build with suppression at the mirror: the lamp's reflection goes black.
- [ ] The path inspector on the ball, a straight reflection with no shadow ray.
- [ ] The inspector's Surface dropdown switching a material from None to Mirror.

## Explainers to build (Manim)

- A lobe narrowing and growing taller with its area fixed, turning into a delta.
- $d$ split into its tangent and normal parts, the normal part flipped.
