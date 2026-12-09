# cp-32-reflectance-spectra

Goal. Make spectral materials easy to author and see. Until now a material's spectrum was invisible until it was
rendered, every surface had one flat color, and the only measured reflectances were the Cornell box's three paints.
This checkpoint draws every spectrum in its inspector, adds the 24 measured patches of a ColorChecker, and lets a
material use an ordinary sRGB texture that becomes a spectrum per texel.

Scene `ColorChecker.unity`: the measured chart on the left and a textured photo of the same chart on the right, under
a D65 panel behind the camera. Select any `SpectralMaterial`, `MeasuredSpectrum`, `LineSpectrum` or `Emitter` to see
its spectrum. A texture goes in a material's Albedo Texture slot and needs Read/Write on in its import settings.

## What changed

1. Every spectral inspector draws its spectrum from 360 to 830 nm over a dimmed strip of each wavelength's hue, with
   the color it gives on screen beside it. The emitter preview resolves its light through `MaterialTable`'s own code
   and `ResolvedEmission.At`, so the inspector and the render can't disagree.
2. BabelColor's averaged reflectances of the 24 ColorChecker patches became `MeasuredSpectrum` assets with one material
   each. `Data/Spectra/README.md` now records the source, license and date of every dataset in the repo.
3. `SpectralMaterial.AlbedoTexture` bakes into two 1024 by 1024 `Texture2DArray` slices, linear colors for RGB mode and
   a sigmoid fit per texel for spectral mode, through `TextureTable`. Each shape reports a `UvMapping` (Quad, Sphere,
   Plane) stored on its object, and Shade reads the four texels around a hit, evaluates each one's spectrum, and blends
   them afterwards.
4. Also: the texture size and the UV mappings are generated enums, `Cie.D65Scale` is cached, and a style pass rewrote
   26 comments that joined clauses with colons or semicolons.

## Free or built?
- **ColorChecker and textured spectral materials** are tier 2, free from spectral transport. We loaded measured reflectances and fit a spectrum per texel, and the colors under any lamp follow from the products.

## Decisions

**[Learn] Why can't the GPU's bilinear filter blend sigmoid coefficients between texels?** Blended coefficients aren't
blended spectra. Right. A texel's spectrum is $S(c_0\lambda^2 + c_1\lambda + c_2)$ with $S$ the sigmoid, and
$S(\frac{1}{2}(x_1 + x_2)) \ne \frac{1}{2}(S(x_1) + S(x_2))$ because $S$ isn't linear, so halfway between a red texel and
a green one the averaged coefficients give a darker or shifted color. The coefficients are 32-bit floats, so precision
isn't the issue, and Metal's lack of float filtering isn't either, since filtering would blend the wrong thing anyway.
Linear RGB can be averaged, which is why RGB mode keeps the hardware filter.

**[Decide] How much texture support?** Quads, planes and spheres, each with its own UV mapping. Quads alone would have
been less work but left the other shapes out; deferring textures would have left cp-32 with only the preview and the
chart.

**[Decide] Where does the ColorChecker come from?** BabelColor's measured averages, as published in the colour-science
library. Real spectral shapes are what make cp-36's metamerism slide work; sigmoid fits from the chart's sRGB values
would have been smooth curves with nothing to show. The sources go in a committed `Data/Spectra/README.md`, since
`References.md` is local only (asked during the round).

**[Decide] Which inspectors get the preview?** All four spectral ones (materials, measured spectra, line lamps,
emitters), not only materials, so every kind of light and surface can be checked by eye.

**[Decide] When is a texture baked?** Once per texture, cached by its update count. A bake is about a second of table
lookups for a 1024 by 1024 texture, so baking on every rebuild would make Timeline-animated scenes crawl, and a baked
asset made by a menu command would go stale whenever the texture was edited.

**[Decide] How are textures stored on the GPU?** One `Texture2DArray` per kind at 1024 by 1024, with a slice index
per material: one binding and simple shader code, about 16 MB per texture. 512 would have looked softer, and separate
textures would need a fixed number of slots in the shader.

**[Decide] What do textures show in cp-32?** A photo of the ColorChecker next to the measured one. The photo uses the
patch materials' own sRGB colors, so under D65 the two charts match while their spectra differ, which sets up cp-33's
comparison and cp-36's metamers.

**Why a UV mapping on every object?** Spheres and planes are both quadrics on the GPU, so the shape type alone can't
say whether a point needs longitude and latitude or a repeating tile. Each `TracedShape` reports its mapping and the
compiler stores it beside the quadric.

**Why does a texture win over a measured spectrum?** It is the most specific description of the surface, the same way
a measured spectrum already wins over the fitted picker color.

## The math

A hit at $(u, v)$ maps to texel coordinates $t = (u, v)\cdot 1024 - \frac{1}{2}$, since texel $k$'s center sits at
$(k + \frac{1}{2})/1024$. With $i = \lfloor t \rfloor$ and $f = t - i$, the reflectance is

$$\rho(\lambda) = \sum_{a, b \in \{0, 1\}} w_{ab}\, S\big(c_{i + (a, b)}(\lambda)\big), \qquad w_{ab} = (a f_x + (1 - a)(1 - f_x))\,(b f_y + (1 - b)(1 - f_y)),$$

with indices wrapped by $\& 1023$. A sphere's UV is $u = \frac{\operatorname{atan2}(x, -z)}{2\pi} + \frac{1}{2}$,
$v = \frac{\arcsin y}{\pi} + \frac{1}{2}$ for the unit direction to the hit; a plane's is $\operatorname{frac}(x, z)$ in
local space; a quad's is its local $(x, y) + \frac{1}{2}$.

## Verification

| Check | Result |
|---|---|
| Untextured scenes at 8 samples against cp-31 (Cornell RGB, spectral and split, measured box, SodiumBox) | byte-identical |
| Inspector previews, each emitter kind integrated back to luminance | $Y$ = 4.995 to 4.997 for Strength 5 (color, measured, blackbody, lines) |
| Dark Skin's color from its measured spectrum | sRGB (115, 82, 68), the chart's published value |
| Spectral against RGB per patch under D65, float means at 256 samples | measured chart 0.9% average and 2.5% worst; textured chart 1.3% and 4.1% (the red patch, where the sigmoid fit is weakest since cp-26) |
| All six wave kernels | compile clean |

## Problems hit and fixes

- `SceneData.hlsl` used `PI` without including `Common.hlsl`. Shade got it through another header, but Generate,
  Intersect and Resolve failed to compile, the renderer's constructor threw, and URP retried every frame, which only
  showed as a repeating "Blitter is already initialized" error. Fixed with the include.
- The Unity CLI changed its JSON format, so the compile script polled for three minutes and reported that the Editor
  didn't answer. The scripts now read both formats.
- Opening a scene from a script unloaded the spectrum assets the script still held, and the first material values
  never reached disk. The ColorChecker build was redone loading everything by path after the scene opened.
- Comparing the two charts' 8-bit pixels was misleading twice over: spectral samples outside sRGB get clipped before
  the average, and the charts sit at different distances from the light. The float sums per patch, each chart against
  itself across modes, measure what was meant.

## Shots to capture

- [ ] The two charts side by side under D65, identical, then under sodium or F11 (cp-36) coming apart.
- [ ] Scrolling through the ColorChecker materials in the inspector with their curves.
- [ ] A textured sphere in the Cornell box in split screen.

## Explainers to build (Manim)

- Two sigmoid spectra and the spectrum of their averaged coefficients, next to their true average.
- A hit landing between four texels, each texel turning into a spectrum before the blend.
