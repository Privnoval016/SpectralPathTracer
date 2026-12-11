# Meshes

Triangle meshes for `TracedMesh`. Each one must import with Read/Write enabled, and with 32-bit indices once it has more than 65,535 vertices.

| Mesh | Triangles | Source |
|---|---|---|
| `CompactDisc.asset` | 256 | A flat ring 12 cm across with a 15 mm hole, 128 segments, normals up. Built by `Tools/Spectral Path Tracer/Meshes/Compact Disc` (`Tools/Editor/MeshGenerators.cs`). |
| `Tumbler.asset` | 2,560 | A drinking glass 10 cm tall, 7.2 cm across at the rim, with a thick base and a rounded rim, spun from a 2D outline in 128 slices. Built by `Tools/Spectral Path Tracer/Meshes/Tumbler And Water`. |
| `TumblerWater.asset` | 768 | The water for the tumbler, filled to 7 cm and half a millimeter inside the glass on every side, since water touching glass would be one medium inside another. Built with the tumbler. |
| `StanfordDragon.obj` | 202,520 | The Stanford dragon, `dragon_vrip_res2.ply` from the Stanford 3D Scanning Repository, Stanford University Computer Graphics Laboratory (https://graphics.stanford.edu/data/3Dscanrep/). Converted to OBJ with area-weighted smooth normals. About 20 cm long, resting at y = 0.053. |
| `TungTungTungSahur.fbx` | 35,818 | "Tung Tung Tung Sahur" by Eks.Art (https://sketchfab.com/3d-models/tung-tung-tung-sahur-91ddd9079bd84019ba4a12e01d93a0d6), CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). Imported Read/Write, 32-bit indices, no materials; Z-up from Blender, so its objects in `Showcases/Glass/DiamondSahur` rotate -90 degrees about x. |

The res2 dragon is a decimated scan. It has no open edges, but about 2,500 edges are shared by four triangles and about 5,000 run the wrong way, so a few thin sheets overlap. In the glass furnace, 1.8% of pixels carry one sample scaled by $\eta^2$ or $1/\eta^2$, and the mean stays at 0.99998.

## StillLife

CC0 models from Poly Haven (https://polyhaven.com) for `Demos/LightSources`. Each is the 1k FBX with its color (diffuse) texture. CC0 needs no credit, but the authors are listed here:

| Model | Triangles | Author |
|---|---|---|
| Food Apple 01 | 7,012 | Oliver Harries |
| Food Lime 01 | 8,100 | Oliver Harries |
| Food Pomegranate 01 | 8,142 | Oliver Harries |
| Lemon | 4,012 | Kuutti Siitonen |
| Wooden Bowl 02 | 4,666 | Kuutti Siitonen |
| Ceramic Vase 01 | 10,296 | James Ray Cock |
| Bananas (the bunch only) | 25,876 | Alexander Shulha |
| Food Pears Asian 01 (pears a and c) | 5,144 | Amal Kumar |
| Food Kiwi 01 | 7,748 | Oliver Harries |

Blender's FBX export leaves each mesh Z-up and 100 times too small. The model's root carries the fix (scale 100, rotated -90 degrees about x), and the traced objects reuse that transform. The importers have Read/Write on, no materials and 32-bit indices. The textures are readable so `TextureTable` can turn every texel into a spectrum.
