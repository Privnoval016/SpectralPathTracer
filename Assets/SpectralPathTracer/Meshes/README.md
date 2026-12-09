# Meshes

Triangle meshes for `TracedMesh`. Each one must import with Read/Write enabled, and with 32-bit indices once it has more
than 65,535 vertices.

| Mesh | Triangles | Source |
|---|---|---|
| `CompactDisc.asset` | 256 | A flat ring 12 cm across with a 15 mm hole, 128 segments, normals up. Generated in the Editor for the CD scene. |
| `StanfordDragon.obj` | 202,520 | The Stanford dragon, `dragon_vrip_res2.ply` from the Stanford 3D Scanning Repository, Stanford University Computer Graphics Laboratory (https://graphics.stanford.edu/data/3Dscanrep/). Converted to OBJ with area-weighted smooth normals. About 20 cm long, resting at y = 0.053. |

The res2 dragon is a decimated scan. It has no open edges, but about 2,500 edges are shared by four triangles and about
5,000 run the wrong way, so a few thin sheets overlap. In the glass furnace that shows as 1.8% of pixels carrying one
sample scaled by $\eta^2$ or $1/\eta^2$, while the mean stays at 0.99998.

## StillLife

CC0 models from Poly Haven (https://polyhaven.com), each the 1k FBX and its color (diffuse) texture, for
`Demos/LightSources`. CC0 needs no credit, but here it is:

| Model | Triangles | Author |
|---|---|---|
| Food Apple 01 | 7,012 | Oliver Harries |
| Food Lime 01 | 8,100 | Oliver Harries |
| Food Pomegranate 01 | 8,142 | Oliver Harries |
| Lemon | 4,012 | Kuutti Siitonen |
| Wooden Bowl 02 | 4,666 | Kuutti Siitonen |
| Ceramic Vase 01 | 10,296 | James Ray Cock |

Blender's FBX export leaves each mesh Z-up and 100 times too small, with the fix on the model's root (scale 100, rotated -90
degrees about x). The traced objects reuse that transform. The importers have Read/Write on, no materials and 32-bit indices.
The textures are readable, so `TextureTable` can turn every texel into a spectrum.
