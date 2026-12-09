# cp-82-meshes

Goal. Triangle meshes, so scenes can hold more interesting glass than spheres, boxes and cut gems, starting with the
Stanford dragon. A mesh needs a BVH (bounding volume hierarchy), since testing 200,000 triangles per ray is far too slow. This
checkpoint merges the roadmap's cp-82 to cp-87: the triangle test, the CPU build, SAH, GPU traversal and traversal order.

## What changed

1. **`TracedMesh`**, a new shape component with a `Mesh` field. The mesh must be readable, and use 32-bit indices past
   65,535 vertices. `AddMesh` returns the mesh's root node, or -1 for an unreadable mesh, which then traces nothing. Meshes
   can't be lamps.
2. **`MeshBvh`** builds one mesh's tree on the CPU, once per mesh (cached by `Mesh`). It uses binned SAH with 16 bins per
   axis. It reorders the triangles so each leaf's triangles sit together.
3. **`MeshTable`** puts every mesh's nodes, triangles, positions and normals into four GPU tables. Each mesh's indices are
   shifted past the ones before it. `GpuObject.MeshNodeStart` points at the mesh's root.
4. **`GpuBvhNode`** is 32 B: `Min`, `LeftOrFirst`, `Max`, `Count`. An interior node (`Count` 0) has its children side by side
   at `LeftOrFirst` and `LeftOrFirst + 1`. A leaf owns `Count` triangles starting at `LeftOrFirst`.
5. **`Shapes/Mesh.hlsl`** holds:
   - `IntersectTriangle`, the watertight test;
   - `HitBox`, the slab test for a node's box;
   - `IntersectMesh`, the stack traversal;
   - `MeshNormals`, the flat and smooth normals at a hit.
6. **`IntersectObject` gained `tmax`, `primitive` and `barycentric`.**
   - `ClosestHit` passes the nearest hit so far as `tmax`, so a mesh behind a closer object barely gets searched.
   - `GpuHit` (now 24 B) stores which triangle was hit and where.
7. **`SurfaceHit.GeometricFacing`**:
   - the flat triangle normal on the arriving side decides `FrontFace`, `BounceRay`'s side and offset, and `CrossSurface`;
   - `Facing`, the smooth normal on that side, is what the BSDF sees;
   - analytic shapes set both to `ObjectNormal`, so every earlier image stays byte-identical.
8. **`Meshes/StanfordDragon.obj`**: Stanford's res2 dragon, 202,520 triangles, credited in `Meshes/README.md`.
9. **`Scenes/Showcases/Glass/GlassDragon.unity`**: the dragon in SF11 glass, on a white floor under the studio lamps.
10. **`Media.hlsl`**: `FogLaneScale` takes `abs` before `pow`, which clears the Metal "pow of a negative" warning (wavelengths
    are positive, so nothing changes).

## The math

### Why a BVH

A ray that tests every triangle does $N$ tests. A BVH wraps the triangles in nested boxes. A ray that misses a box skips
everything inside it, so a ray descends about $\log_2 N$ levels and tests only the few triangles in the leaves it reaches.
For the dragon that's a few dozen box tests and around 10 to 20 triangle tests, instead of 202,520.

### The surface area heuristic

For random rays, the chance that a ray hitting a convex box $P$ also hits a convex box $C$ inside it is
$A_C/A_P$, the ratio of their surface areas (Crofton's formula). So the expected cost of splitting a node into left and right is

$$C = C_{trav} + \frac{A_L}{A} N_L C_{tri} + \frac{A_R}{A} N_R C_{tri}$$

With $C_{tri} = 1$ and $C_{trav} = 1$, a leaf costs $N$. A split is kept when it beats $N$. A run with more than 16
triangles is split anyway, at the median if no cut works.

### Binning

Trying every triangle as a cut plane costs $O(N^2)$ per level, or $O(N\log N)$ with sorting. Binning drops each centroid into
one of 16 bins along an axis, then sweeps once from each side. That gives every one of the 15 cut planes its two box areas
and counts in $O(N)$. It is nearly as good as the full sweep.

### Traversal

The ray moves into the mesh's local space. The map is affine, so $t$ is the same in both spaces. A stack holds the nodes
still to visit:
- Each popped box is tested against $[t_{min}, t]$, with $t$ the nearest hit so far, so boxes past a hit are skipped.
- An interior node pushes the farther child first, so the nearer one comes off next. Its hit shrinks $t$ and culls most of the
  far side.

### The watertight triangle test

The test picks the axis the ray runs most along and calls it $z$. It shears the triangle so the ray points straight down $z$
from the origin. Then three edge functions $U, V, W$ give twice the signed area the ray sees opposite each corner. Mixed signs
mean a miss. Two triangles sharing an edge compute that edge's function from the same two corners, so a ray on the edge can't
miss both. The hit is

$$t = \frac{U z_A + V z_B + W z_C}{U + V + W}$$

scaled by $1/d_z$, with barycentrics $(V, W)/(U + V + W)$.

### Shading normals against the flat triangle

The dragon's vertex normals make it look smooth. They disagree with the flat triangle near silhouettes. If a smooth normal
decided which side a ray is on, a refracted ray could be offset onto the wrong side and hit the same triangle again. So:
- the flat normal, turned to agree with the smooth one (the scan's winding is unreliable), decides the side, the offset and
  the in-glass flag;
- the smooth normal only shades.

## Free or built?
- **Triangle meshes and the BVH** are tier 4 machinery. They create no effect and let the renderer hold complex glass shapes.
- **Colored caustics under the glass dragon** are tier 3 and tier 4. The $n(\lambda)$ in the glass gives the colors, and light tracing makes the caustic findable.

## Decisions

**[Learn] The full dragon has about 871,000 triangles. With a good BVH, how many does one ray test?** A few to a few dozen
(right). A ray descends about 20 levels, skipping every box it misses, and only tests the leaves it reaches.
- *All 871k*: that's brute force, the reason a BVH exists.
- *About half*: still linear in $N$.
- *Exactly 20*: one level isn't one triangle. Leaves hold a handful each, and some branches are visited and then rejected.

**[Learn] Why does SAH use surface area?** It's the hit probability. The learner picked "rays enter through the surface",
which was wrong.
- For random rays, a ray hitting the parent box hits a child box with probability $A_{child}/A_{parent}$. Each term of the
  cost is that probability times the child's triangle tests, its expected cost.
- *Rays enter through the surface* describes where traversal starts, not why area weights cost. A box twice as tall but
  equally deep would be hit more often, and only area captures that.
- *Volume is too slow*: volume is cheaper to compute than area. It's simply the wrong measure, since a thin flat box has
  almost no volume but is hit often.
- *Bigger boxes hold more triangles*: the count is already $N$ in the formula. Area is the other factor.

**[Learn] What's the catch with interpolated vertex normals?** Shading and geometric normals differ (right). Front/back tests
and offsets must use the flat triangle's normal. The smooth one is only for shading.
- *None*: the interpolated normal belongs to an imagined smooth surface, not the triangles the ray actually hits.
- *Slower traversal*: nodes store boxes only. Normals live in their own table, read once per hit.
- *It breaks MIS*: the pdfs use whichever normal the BSDF uses, which is consistent.

**[Decide] How does the dragon get into the project?** Commit the res2 dragon, about 200k triangles (recommended, chosen). It
is 14 MB as OBJ and works in any clone.
- *Full 871k committed*: a heavier clone and slower builds, for detail a 1080p frame barely shows.
- *Full 871k kept out of git*: a clone would open a scene with a missing mesh.

**[Decide] After the furnace found the scan's stray samples, what next?** Build the dragon scene (recommended, chosen). The
flaws are 1.8% of pixels carrying one stray sample in a pure furnace, invisible in a lit scene.
- *Prove it's the scan first*: 30 to 60 minutes of mesh repair. The clean sphere mesh already showed the traversal is right.

### Decisions made without asking

- **One checkpoint instead of six.** cp-82 to cp-87 are one feature: a mesh can't be seen without all of them. cp-83's brute
  force was skipped, since the dragon can't render without the tree.
- **Binned SAH with 16 bins and leaves of up to 4**, split only when SAH beats the leaf, forced past 16. These are the standard
  values (pbrt uses 12 bins). The dragon gets 132,983 nodes, depth 20, at most 6 triangles per leaf.
- **Children side by side**, so a node needs one index field, and a 32 B node that packs into two `float4` reads.
- **The build runs on the CPU and is cached per mesh.** Moving any object never rebuilds a tree, because the tree lives in
  local space and the object's matrix moves the ray instead.
- **A 48-entry traversal stack.** The deepest tree is 20 levels, and the stack holds at most one sibling per level.
- **Triangles as float4 corner indices.** Floats are exact up to $2^{24}$ (16.7 million vertices), and the tables stay `float4`
  like positions and normals.
- **The geometric normal is turned to agree with the vertex normals.** The scan has about 5,000 edges wound the wrong way, so
  winding can't be trusted. The vertex normals point outward.
- **Analytic shapes skip `tmax`**, so their code paths, and images, are exactly as before.
- **SF11 instead of diamond for the scene.** Diamond's $n = 2.42$ traps light in the dragon's thin limbs (a dark, speckled
  dragon at 64 bounces). SF11 ($n \approx 1.78$) still shows fire and reads as glass.
- **A white floor and a gray gradient sky** (zenith 0.5, horizon 0.25, ground 0.02), with the camera tilted 30 degrees down
  to hide the horizon. The studio's 0.08 floor made the glass vanish into black. Proper look-dev is for the visuals pass.
- **Strategy MIS for the stills**, so the dragon's caustics reach the floor through light paths and joins.
- **The furnace check uses a bounce cap of 1000.** At 64, a faceted glass sphere traps a few grazing paths and loses them,
  which looked like a traversal bug.

## Problems hit

- **`Object.GetInstanceID()` is a compile error in Unity 6.5** (obsolete as error). The cache is now keyed by the `Mesh`
  object itself.
- **The first dragon renders were nearly black**: the test pin uses 4 bounces, and a glass dragon needs dozens.
- **The furnace showed pixels between 0.35 and 2.2 on the dragon.** Tracking it down:
  1. Roulette off: still spread.
  2. Flat normals only: still spread, so it isn't the shading normals.
  3. Unity's sphere mesh as glass: 0.15% of pixels off, all near grazing edges, each missing one or two of 64 samples. Raising
     the bounce cap to 1000 left only 2 pixels in 518,400. So that was the cap.
  4. The dragon at a cap of 1000 still has 1.8% of pixels with one sample scaled by $\eta^{\pm 2}$: a path crossed a
     surface without crossing its partner. Counting the scan's edges found 2,498 shared by four triangles and 5,068 wound the
     wrong way, so thin sheets overlap. It's the data.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console after a rendered frame | clean (no errors, no warnings) |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| FurnaceGlass with the analytic sphere, RGB, 64 bounces | 1.00000 in every pixel |
| Unity sphere mesh (760 triangles) as glass, bounce cap 1000 | 1 in all but 2 of 518,400 pixels |
| Stanford dragon as glass, bounce cap 1000 | mean 0.99998, 1.8% of pixels with one stray $\eta^{\pm 2}$ sample |
| BVH of the dragon | 132,983 nodes, 66,492 leaves, depth 20, at most 6 triangles per leaf |
| GlassDragon spectral, MIS, 64 bounces, 1920 by 1080, 256 samples | 38 s |
| GlassDragon RGB, the same | 38 s |

Stills: `Recordings/Stills/glass-dragon-spectral.png` and `glass-dragon-rgb.png`.

Windows (DX12) is still unchecked. The roadmap put a Windows check at cp-85, and this checkpoint covers it.

## Shots to capture

- [ ] The dragon turning on a turntable, glass catching the lamps.
- [ ] A BVH heatmap (box tests per pixel) beside the beauty shot, for the engine-room montage.
- [ ] The furnace mask: the scan's overlapping sheets lighting up as red and blue speckle.

## Explainers to build (Manim)

- A ray descending the tree: boxes it misses graying out with everything inside them.
- SAH: a parent box, two candidate cuts, and the area ratios as hit chances.
- The sheared triangle: the ray turned to point down $z$, three edge areas, and the shared edge both triangles agree on.
- A smooth normal against the flat triangle at a silhouette, and the refracted ray that would leak without the flat normal.
