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
