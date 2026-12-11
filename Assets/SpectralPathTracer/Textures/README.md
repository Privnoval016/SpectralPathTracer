# Textures

| File | What it is |
|---|---|
| `ColorCheckerPhoto.png` | A stand-in "photo" of the ColorChecker, used for the textured chart in `Showcases/Color/ColorChecker`. |
| `Environments/studio_small_09_2k.hdr` | Studio Small 09 is a dark studio with softboxes, used as the HDRI sky for glass reflections (cp-83). |
| `Environments/studio_small_08_2k.hdr` | Studio Small 08 is a low-contrast studio. |
| `Environments/brown_photostudio_02_2k.hdr` | Brown Photostudio 02 is a warm studio with daylight. |
| `Surfaces/wood_table_001_diff_2k.jpg` | Wood Table 001 (CC0, Poly Haven, by Dimitrios Savva and Rico Cilliers), the still life's tabletop. |
| `Surfaces/TungTungTungSahur.png` | The color texture of "Tung Tung Tung Sahur" by Eks.Art (CC BY 4.0, see `Meshes/README.md`), for the textured figure in `Showcases/Glass/DiamondSahur`. Readable, so `TextureTable` can turn every texel into a spectrum. |

`ColorCheckerPhoto.png` was generated at cp-32 from the sRGB colors of the 24 ColorChecker patch materials (see `Docs/Checkpoints/cp-32-reflectance-spectra.md`), so no license applies. Under D65 it matches the measured chart while its spectra differ, which sets up cp-33's upsampling comparison and cp-36's metamers. The texture must stay readable so `TextureTable` can turn every texel into a spectrum.

The three HDRIs are CC0 from Poly Haven (https://polyhaven.com), by Sergej Majboroda, at 2k (2048 by 1024). They are imported readable, uncompressed and without mipmaps so `EnvironmentMap` can fit every texel's spectrum once.
