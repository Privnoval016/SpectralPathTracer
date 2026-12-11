# Spectral Path Tracer

![A white beam split into a rainbow by a prism, with a staged outline of the prism](Docs/Media/cover.jpg)

A bidirectional path tracer that utilizes wavelength instead of RGB color for special effects.

Created for CS334's final project by Pranav Sukesh at Purdue University

## Features

The features below are each covered in detail in a checkpoint document.

### Path tracing on the GPU

- Wavefront path tracer built as a URP render feature from compute kernels
- Progressive accumulation, Russian roulette, and a hashed sampler (PCG)
- Spheres, quadrics, planes, quads, boxes, convex shapes and prisms, cut gems, and triangle meshes with a binned SAH BVH
- Next event estimation
- HDRI environment sky with importance sampling
- Light tracing into a splat buffer, bidirectional connections, and multiple importance sampling with a balance heuristic
- Fog volumes with free-flight sampling and Henyey-Greenstein scattering

### Spectral rendering

- Four hero wavelengths per path, drawn from a per-scene distribution over 0.02 nm bins
- CIE 1931 XYZ color, gamut mapping and sRGB display, plus an RGB mode for split-screen comparisons with a draggable divider
- Lights: blackbodies, measured CIE fluorescent and LED lamps, line spectra, and collimated beams
- Materials: Lambertian, mirror, glass with exact Fresnel, dispersion and Beer-Lambert absorption, metals from measured complex indices, thin-film interference, and diffraction gratings
- Wavelength-dependent fog
- Time-resolved light rendering

### Tools

- Movie mode (Timeline to frames to video), a render queue, and white furnace scenes that check energy conservation

## Acknowledgements

Thanks to CS334 for exposition into global illumination and computer graphics in general.

AI Usage: Claude Opus 5.5 was used for project planning, repository documentation, debugging, editor tooling/testing, and as a coding assistant. This project's end goal was to teach me about GPU programming/global illumination techniques, so AI was used accordingly to best supplement my understanding of the concepts and accelerate implementation.

## Media

![A white beam through a prism](Docs/Media/prism-on-black.jpg)
*A white beam through an SF11 glass prism in thin haze. The glass bends each wavelength by a different amount.*

![Gem cluster](Docs/Media/gem-cluster.jpg)
*Cut stones (diamond, ruby, sapphire, emerald, amethyst) with their real refractive indices. The diamond's internal colors come from its index changing with wavelength, and the colored stones are tinted by absorption.*

![Tung Tung Tung Sahur in gold, diamond and its original texture](Docs/Media/sahur-trio.jpg)
*"Tung Tung Tung Sahur" by Eks.Art three times: gold from measured optical constants, diamond with real dispersion, and the model's own texture turned into spectra.*

![Glass dragon](Docs/Media/glass-dragon.jpg)
*The Stanford dragon in glass (202,520 triangles), traced through the BVH.*

![Soap bubble](Docs/Media/soap-bubble.jpg)
*A soap bubble. Its colors come from thin-film interference, and the film is thinnest at the top where it drains.*

![Compact disc](Docs/Media/compact-disc.jpg)
*A compact disc. Its grooves act as a diffraction grating and send each wavelength off at its own angle.*

![Caustic box](Docs/Media/jensen-caustic-box.jpg)
*A mirror ball and a glass ball in the Cornell box. The caustic under the glass ball comes from light tracing and MIS.*

![Glass of water](Docs/Media/glass-of-water.jpg)
*A tumbler of water on a white card. The glass throws a bright caustic into its own shadow.*

![Still life under sodium light](Docs/Media/still-life-sodium.jpg)
*A still life under a low-pressure sodium lamp. The lamp's light is almost a single wavelength, so every color collapses to one hue.*

![Veach egg](Docs/Media/veach-egg-mis.jpg)
*Veach's glass egg. A small lamp sealed inside a glass egg is the only light in the Cornell box.*

## Sources and such

### Papers and books

- James T. Kajiya. 1986. The Rendering Equation. SIGGRAPH '86.
- Eric Veach and Leonidas J. Guibas. 1995. Optimally Combining Sampling Techniques for Monte Carlo Rendering. SIGGRAPH '95.
- Eric P. Lafortune and Yves D. Willems. 1993. Bi-directional Path Tracing. Compugraphics '93.
- Samuli Laine, Tero Karras and Timo Aila. 2013. Megakernels Considered Harmful: Wavefront Path Tracing on GPUs. HPG '13.
- Alexander Wilkie, Sehera Nawaz, Marc Droske, Andrea Weidlich and Johannes Hanika. 2014. Hero Wavelength Spectral Sampling. EGSR 2014.
- Wenzel Jakob and Johannes Hanika. 2019. A Low-Dimensional Function Space for Efficient Spectral Upsampling. Eurographics 2019.
- Brian Smits. 1999. An RGB-to-Spectrum Conversion for Reflectances. Journal of Graphics Tools 4(4).
- Sven Woop, Carsten Benthin and Ingo Wald. 2013. Watertight Ray/Triangle Intersection. JCGT 2(1).
- Mark Jarzynski and Marc Olano. 2020. Hash Functions for GPU Rendering. JCGT 9(3).
- Tom Duff et al. 2017. Building an Orthonormal Basis, Revisited. JCGT 6(1).
- Peter Shirley and Kenneth Chiu. 1997. A Low Distortion Map Between Disk and Square. Journal of Graphics Tools 2(3).
- Carsten Waechter and Nikolaus Binder. 2019. A Fast and Robust Method for Avoiding Self-Intersection. Ray Tracing Gems, chapter 6.
- L. G. Henyey and J. L. Greenstein. 1941. Diffuse Radiation in the Galaxy. Astrophysical Journal 93.
- Matt Pharr, Wenzel Jakob and Greg Humphreys. 2023. Physically Based Rendering: From Theory to Implementation, 4th edition. MIT Press.

### Data

- CIE 1931 color matching functions: CVRL, http://cvrl.ioo.ucl.ac.uk
- D65, metal n and k, and Smits' basis spectra: pbrt-v3 and pbrt-v4 source, https://github.com/mmp/pbrt-v4
- CIE fluorescent (F1 to F12) and LED illuminants: CIE 015:2018, via the colour-science library
- ColorChecker reflectances: BabelColor (Danny Pascale), www.babelcolor.com
- Cornell box reflectances and emission: Cornell University Program of Computer Graphics, https://bowers.cornell.edu/computer-graphics/data
- Spectral lines: NIST Atomic Spectra Database, https://physics.nist.gov/asd
- Glass indices: Schott catalog (N-BK7, N-SF11), Malitson 1965 (fused silica), Peter 1923 (diamond)

### Models and textures

- Stanford dragon: Stanford 3D Scanning Repository, https://graphics.stanford.edu/data/3Dscanrep/
- "Tung Tung Tung Sahur" by Eks.Art, https://sketchfab.com/3d-models/tung-tung-tung-sahur-91ddd9079bd84019ba4a12e01d93a0d6, licensed CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/)
- Still life models, wood texture and studio HDRIs: Poly Haven (CC0), https://polyhaven.com, with authors credited in `Assets/SpectralPathTracer/Meshes/README.md` and `Assets/SpectralPathTracer/Textures/README.md`
