# cp-83-environment-sky

Goal. An HDR photo as the sky, so glass, soap film and metal have something real to reflect. It's the first step of the
look-dev pass for the presentation. This version has no importance sampling. cp-84 adds it.

## What changed

1. **`Sky`** gained `Environment` (an equirectangular HDR texture), `EnvironmentStrength` and `EnvironmentRotation` (degrees).
2. **`EnvironmentMap`** (Compilation) bakes the photo once, rebaking only when it's swapped or edited. It produces:
   - a color texture (linear RGB, half float, for RGB mode and the Smits and box upsamplers);
   - a coefficient texture (each texel's unbounded sigmoid fit, its brightness in w);
   - the photo's mean color, weighted by $\sin\theta$ so the poles count less.
3. **`SceneSky`** tracks the photo, strength and rotation as sky changes, which restarts accumulation. The wavelength
   distribution uses the photo's mean spectrum in place of the three colors.
4. **`FrameConstants`** gained `_EnvironmentStrength` (0 when there's no photo) and `_EnvironmentRotation`, growing to 304
   bytes. **`SceneBuffers`** binds `_EnvironmentColors` and `_EnvironmentCoefficients` to every kernel.
5. **`Sky.hlsl`**:
   - `EnvironmentUv` maps a direction to the photo;
   - `EnvironmentShape` blends the four texels around a direction as spectra, like albedo textures do;
   - `SkySpectrum` multiplies by strength and D65, and `SkyRadiance` samples the color texture in RGB mode.
6. **Three CC0 HDRIs** from Poly Haven in `Textures/Environments/`: Studio Small 09, Studio Small 08 and Brown Photostudio 02.

## Free or built?

- **The HDRI sky** is tier 4 machinery: a light source we built. Once it's in, its reflections in glass and film, and the
  colors it gives them, are free.

## The math

### An HDR texel as a spectrum

A texel stores linear RGB that can exceed 1, like (5, 3, 1). The sigmoid fit only covers reflectances between 0 and 1, so the
texel is split into a shape and a scale. The fit is done at half brightness, $(5, 3, 1)/10$, and the scale 10 goes in w. On the
GPU, the sigmoid is evaluated, multiplied back by the scale, and multiplied by D65, since an RGB light's white means daylight
white. Lamps with RGB emission already work this way, so the sky matches them exactly.

### Equirectangular lookup

$u = \frac{\operatorname{atan2}(d_x, d_z) + r}{2\pi} + \frac{1}{2}$ and $v = \frac{\arcsin d_y}{\pi} + \frac{1}{2}$, with $r$
the rotation. $u$ grows as you turn right from $+z$, so the photo isn't mirrored, and $v = 1$ is straight up, Unity's top row.
Lookups wrap around in $u$ and clamp at the poles.

### Why no importance sampling yet, and what it costs

Paths only find the sky by bouncing into it.
- **Mirror and glass reflections are clean.** A specular bounce from a pixel always lands on the same spot of the sky.
- **Matte surfaces lit by small bright parts of the photo are grainy.** A diffuse bounce rarely finds a softbox, and the rare hit
  is huge. The first test (the glass dragon on a white floor under Studio Small 09) showed exactly that.

## Decisions

**[Learn] How should an HDR texel (5, 3, 1) become a spectrum?** Shape times scale times D65 (right). Divide out the brightness,
fit the smooth sigmoid to the shape, multiply the brightness back, and multiply by D65, the white an RGB light assumes.
- *Fit the raw values*: the fit only covers 0 to 1.
- *Three spikes*: that is RGB pretending to be spectral, and it would make every surface look like it's lit by a three-line lamp.
- *A blackbody*: most sky colors aren't on the Planckian locus.

**[Learn] Which renders get noisy without importance sampling?** Matte surfaces lit by a small bright light in the photo
(right answer). The learner picked "glass and mirror reflections".
- **Matte surfaces:** diffuse bounces pick random directions and rarely hit a small softbox. Most samples miss it and a few hit
  it hard, so the image shows fireflies and grain.
- *Glass and mirror reflections*: a specular bounce from a pixel always lands on the same spot of the photo, so there's nothing
  random to average. They stay clean.
- *The background*: camera rays that miss see a fixed spot, also clean.
- *None of them*: the issue is how small and bright the brightest spot is, not how smooth the photo is.

**[Decide] Add an HDRI sky?** A simple HDRI sky (recommended, chosen). After seeing the grain, the learner chose to add
importance sampling next (cp-84).

### Decisions made without asking

- **Full 2k resolution, not the 1024 slices albedo textures use.** A background behind a 1080p frame needs the detail.
- **The bake fits every texel once** (2 million sigmoid lookups, about a second), only when the photo changes.
- **Four-texel spectral blending.** Interpolating sigmoid coefficients directly isn't linear in color.
- **The mean color weighted by $\sin\theta$** for the wavelength distribution, so the stretched poles don't dominate.
- **Studio HDRIs** with broad softboxes and no tiny sun, which suit glass and are the gentlest case without importance sampling.
- **`SkyRadiance` was reshaped to one return** to clear a Metal "potentially uninitialized" warning. Its comments are unchanged.

## Problems hit

- **`Texture2D.updateCount` is a `uint`** in this Unity version, so a compile error.
- **Two Metal warnings:** a return path and a signed modulus. Fixed.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console after rendered frames | clean |
| Cornell spectral and RGB, ColorChecker, MirrorBox, PrismBeam, FogCornell, SlowMotionLight, SoapBubble, CompactDisc, LightSources, MilkyTank | byte-identical (no photo sky) |
| GlassDragon (no photo sky) | 61 of 518,400 pixels differ by one 8-bit level, compiler float rounding, as at cp-67 |
| GlassDragon under Studio Small 09, 128 samples | glass reflects the studio, and the HDRI-lit white floor is grainy as predicted (13 s) |
