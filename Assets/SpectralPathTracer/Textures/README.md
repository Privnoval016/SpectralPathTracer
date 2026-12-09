# Textures

| File | What it is |
|---|---|
| `ColorCheckerPhoto.png` | A stand-in "photo" of the ColorChecker for the textured chart in `Showcases/Color/ColorChecker`. |

`ColorCheckerPhoto.png` is not an outside photo. It was generated at cp-32 from the 24 ColorChecker patch materials' own sRGB
colors (see `Docs/Checkpoints/cp-32-reflectance-spectra.md`), so no license applies. Under D65 it matches the measured chart
while its spectra differ, which sets up cp-33's upsampling comparison and cp-36's metamers. The texture must stay readable,
so `TextureTable` can turn every texel into a spectrum.
