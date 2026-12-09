# cp-55-gamut-and-tonemap

Goal. Show spectral colors honestly. A rainbow's pure wavelengths lie outside sRGB, and Display clamped each channel, which
made out-of-gamut colors too bright and flattened neighboring wavelengths into bands. Gamut mapping now brings them in at
their true luminance. An AgX tone curve rolls bright light off film-style. Both are display settings, off by default.

## What changed

1. **`Shaders/Include/DisplayTransform.hlsl`.**
   - `DesaturateIntoGamut` mixes an out-of-gamut color with gray of the same luminance until no channel is negative.
   - `AgX` and `AgXContrast` are the published polynomial fit of AgX's curve, with its inset and outset matrices.
2. **`Display.compute`.** A `MapToDisplay` step runs after exposure: gamut first, then the tone curve, and AOVs skip it as they
   skip exposure. The final clamp stays.
3. **Settings.** `GamutMapping` (off) and `ToneMapping` (`None` or `AgX`, a generated enum), passed to the kernel as uniforms by
   `DisplayStage`. They are display-only, like exposure, so changing them doesn't restart accumulation.

## The math

### Why spectral colors leave sRGB

Mixtures of sRGB's three primaries can only reach the triangle the primaries span on the chromaticity diagram. Pure
wavelengths trace the horseshoe-shaped spectrum locus, which lies entirely outside that triangle. Matching a pure wavelength
takes a negative amount of one primary: 490 nm needs about $-0.5$ red relative to its green and blue.

### What clamping did

Setting a negative channel to 0 adds that primary, so the color gets paler and brighter. Neighboring wavelengths clamp to
nearly the same color, which makes flat bands, and the brightness steps where a channel crosses 0.

### Desaturating at equal luminance

With $Y = 0.2126R + 0.7152G + 0.0722B$ (linear sRGB's luminance), mixing a fraction $t$ of the color toward gray $(Y, Y, Y)$
moves its lowest channel $c$ to $c + t(Y - c)$, which reaches 0 at

$$t = \frac{c}{c - Y}.$$

Luminance doesn't change along the mix, so brightness stays exact. Hue order survives, since each color moves straight toward
gray. Colors already in gamut get $t = 0$ and aren't touched. A color with no positive luminance becomes black.

### AgX

AgX works in log space:
1. Inset the color slightly toward gray (a 3x3 matrix).
2. Take $\log_2$, clamped between $-12.47$ (10 stops under middle gray) and $4.03$ (6.5 stops over).
3. Rescale to $[0, 1]$ and apply a sigmoid contrast curve (a 6th-degree polynomial fit).
4. Outset with the inverse matrix, then raise to the power 2.2 to get linear light back for the sRGB encoding blit.

Middle gray 0.18 encodes to 0.606, and the curve takes it to 0.498: AgX's intended mid-gray of about 0.5.

## Free or built?
- **Gamut mapping** is tier 4. The spectral colors were already right. Pure wavelengths lie outside sRGB, and the display step brings them in at true luminance instead of clamping them into flat bands.
- **The AgX tone curve** is tier 4. It is a display option for bright highlights, off by default, and not used in the demo look.

## Decisions

**[Learn] Why does 490 nm have a negative channel?** Pure wavelengths lie outside sRGB's triangle. Right. Brightness scales
all channels equally, the matrix is exact (cp-25 checked D65 to 3 decimals), and display subpixels don't map to wavelengths.

**[Learn] What does per-channel clamping do to a rainbow?** Neighbors collapse into flat bands, and brightness jumps. The answer
given was that the hue flips to its complement. But clamping moves one channel toward 0, which only pales the color toward
gray along that axis, so no opposite hue can appear. Clamping also doesn't darken (it adds light), and the banding is the
shader's doing, not the monitor's.

**[Decide] How are colors brought into gamut?** Desaturate at equal luminance (recommended). It keeps luminance and hue order,
leaves in-gamut colors alone, and is one formula. Smooth ACES-style compression gives softer gradients at the edge but also
moves in-gamut colors. Keeping the clamp keeps the bands.

**[Decide] How are highlights tone mapped?** AgX (recommended), off by default. Reinhard on luminance would keep very bright
saturated colors saturated, so they'd read as flat discs. No curve clips beams flat.

**Decisions made without asking, recorded for the video:**

- **The pace.** Code written right after the questions, as since cp-54.
- **Both settings off by default**, so every existing image and baseline stays byte-identical, and the look is a choice per shot.
- **Gamut before tone.** AgX's $\log_2$ can't take a negative channel, so the gamut map comes first. If AgX runs without it,
  the input is floored at $10^{-10}$.
- **Display-only uniforms** set by `DisplayStage`, not frame constants. The frame constant buffer is full at 256 bytes, and
  these settings don't touch accumulation.
- **The spectrum strip keeps its own white-adding.** The learner's earlier code for it is unchanged, so the strip shows the
  same as before.
- **AgX's matrix orientation.** The published matrices are column-major GLSL, so they're written with columns as rows and
  applied as `mul(color, matrix)`.

## Verification

| Check | Result |
|---|---|
| Compile, 13 kernel files | no messages |
| Cornell spectral and RGB, ColorChecker, display defaults | byte-identical to cp-51 |
| BacklitPrism spectral, 256 samples: 54,616 out-of-gamut pixels (luminance 0.02 to 0.6), displayed over true luminance | clamped: 1.247 at the median, 1.871 at the 90th percentile |
| The same with gamut mapping | 0.9996 at the median, 0.994 to 1.005 from the 10th to the 90th percentile (8-bit quantization) |
| AgX at middle gray, by hand | 0.18 to display 0.498 |
| Console | empty |

**AgX's look.** On BacklitPrism's bright bars, which sit about 2.5 stops over middle gray, AgX's base look washes the rainbow out,
and even at $-2$ stops its yellows go olive. That is AgX's known base character; Blender adds a "Punchy" look on top for
saturated scenes. Gamut mapping alone keeps the rainbow vivid and correct, so it's the demo's choice. AgX is there for bright
beams and caustics where highlight roll-off matters more than saturation.

## Shots to capture

- [ ] BacklitPrism clamped against gamut mapped: the clamp's bright cyan and violet bands settling to their true brightness.
- [ ] A bright caustic with tone mapping off and with AgX: a flat clipped spot against a hot core rolling off to white.

## Explainers to build (Manim)

- The chromaticity horseshoe with sRGB's triangle inside it, a rainbow tracing the horseshoe's edge outside the triangle.
- A color sliding toward gray at constant luminance until it crosses into the triangle.
