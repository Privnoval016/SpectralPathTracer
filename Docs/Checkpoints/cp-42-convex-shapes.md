# cp-42-convex-shapes

Goal. Solids that light can pass through, with an inside, an outside and flat faces, so glass has something to bend
light in. A convex polyhedron is the region inside several planes at once, and one intersection test covers every
one of them: a box is 6 planes, a triangular prism 5.

Scene `Prism.unity`: the Cornell box with the tall block swapped for a 20 cm triangular prism, matte for now. cp-43
makes it glass.

## What changed

1. **Components.** `TracedConvex` (abstract) adds its faces to the scene's plane table, each as $(n, h)$ in the
   GameObject's local space with $n$ pointing out. `TracedPrism` (equilateral triangle of side `Side`, apex up,
   extruded `Length` along z) and `TracedBox` (`Size`) supply the planes. `TracedShape.AddPlanes` is a no-op for every
   other shape.
2. **Plane table.** `PlaneTable` collects the planes, `GpuObject` gained `PlaneStart` and `PlaneCount` (152 to 160
   bytes), and `SceneBuffers` binds `_Planes`.
3. **`Shapes/Convex.hlsl`.** `IntersectConvex` keeps the last plane the ray enters and the first it leaves.
   `ConvexNormal` finds the face a point lies on.
4. **`SceneData.hlsl`.** `IntersectObject` and `ObjectNormal` test `SHAPETYPE_QUAD` explicitly instead of treating every
   non-quadric as a quad, the cleanup the architecture review scheduled for this checkpoint, and gained the convex
   branch.

## The math

### Half-spaces

A face is a plane with outward normal $n$ and offset $h$. The solid is every point inside all of them,

$$S = \{\,x : n_i \cdot x \le h_i \text{ for every face } i\,\}.$$

A ray $x(t) = o + t\,d$ crosses face $i$'s plane at

$$t_i = \frac{h_i - n_i\cdot o}{n_i\cdot d} .$$

With $n_i\cdot d < 0$ the ray moves against the outward normal, so the crossing enters that half-space. With
$n_i\cdot d > 0$ it leaves. With $n_i\cdot d = 0$ the ray keeps the same $n_i\cdot x$ forever, so it misses if it
starts outside that face ($n_i\cdot o > h_i$) and the face sets no limit otherwise.

### The slab test

Inside the solid means inside every half-space at once, which only holds after the last entry and before the first
exit:

$$t_{\text{enter}} = \max_{n_i\cdot d < 0} t_i, \qquad t_{\text{exit}} = \min_{n_i\cdot d > 0} t_i, \qquad \text{hit} \iff t_{\text{enter}} \le t_{\text{exit}} .$$

This is Kay and Kajiya's slab test for boxes, generalized to any convex solid. The hit is the entry for a ray from
outside and the exit for a ray from inside, which refraction needs:

$$t = \begin{cases} t_{\text{enter}} & t_{\text{enter}} > t_{\min} \\ t_{\text{exit}} & \text{otherwise.} \end{cases}$$

### The normal

Only $t$ is stored, so the normal is found again from the hit point. On the surface every $n_i\cdot x - h_i \le 0$,
and the face the point lies on is the one at 0, so the largest value names it. The planes live in local space, so
the world normal is $M^{-\top} n$, the inverse transpose of the world to local matrix applied as `transpose(worldToLocal)`.

### Local space

The ray goes into the shape's local space like a quad's, and $t$ is the same in both spaces because the direction is
transformed by the same linear map and not normalized. $n\cdot x \le h$ survives any affine map, so a moved, rotated or
stretched prism needs no new planes.

The prism's faces: the inradius of an equilateral triangle of side $s$ is $s/(2\sqrt3)$, the base normal is $(0, -1, 0)$
and the slopes' normals are it turned by $\pm 120^\circ$, $(\pm\cos 30^\circ, \sin 30^\circ, 0)$.

## Decisions

**[Learn] When does a crossing enter a face's half-space?** When $n\cdot d < 0$. Right. The ray moves against the
outward normal. $n\cdot d > 0$ is leaving, $n\cdot o < h$ is about where the ray starts, and $t > 0$ only says the
crossing is in front.

**[Learn] When does the ray pass through the solid?** When the largest entering $t$ is at most the smallest leaving
$t$. Right. A ray grazing past a cube's corner enters $x$ at 1, leaves it at 2 and enters $y$ at 3, so the last entry
comes after the first exit and it misses. "Some entry before some exit" is true for that miss too, and positivity
doesn't look at order at all.

**[Learn] A ray starts inside. Which $t$ is the hit?** The smallest leaving $t$. The answer given was the smallest
positive $t$ of any face, which is the same number when the origin is inside, since then every positive $t$ is a
leaving one. It fails from outside, where most plane crossings are off the face: a ray from $(2, 2, 0)$ going $-x$
crosses the unit cube's $x = 0.5$ plane at $y = 2$. The code's rule takes the entry from outside and the exit from
inside, and misses when the interval is empty.

**[Decide] Where do the planes live?** A plane side table, `_Planes`, with `PlaneStart` and `PlaneCount` on the object.
It allows any number of faces and keeps planes in local space. Four planes packed into the unused quadric matrix can't
make a prism or a cube, and triangles with a BVH are Ch12's mesh work. The table should be generalized later, for
example into one shape-data table that planes, triangles or CSG pieces all index.

**[Decide] How do convex shapes appear as components?** A `TracedConvex` base with `TracedPrism` and `TracedBox`, each
supplying its planes, so the compiler never asks which shape it is. A prism alone would repeat the plumbing for the
next shape, and a hand-typed plane list is error prone.

**[Learn] Which face's normal at a hit point?** The face the point lies on, the largest $n\cdot x - h$. Right. The face
most facing the ray can be one it never touched, averaging normals smooths a flat face, and the first face in the list
is just one of several outward directions.

**[Learn] A ray parallel to a face?** Miss if it starts outside that face, otherwise no limit. The answer given was to
nudge the direction, which changes the answer instead of computing it: a ray skimming a box's top face would enter or
miss depending on the nudge's sign, and nudging every ray would change every image. A tiny but nonzero $n\cdot d$
already gives a huge $t$ that the min and max handle.

**[Decide] Texture coordinates?** None yet. Prisms are glass from cp-43 on, so faces use the quad mapping's fallback.

**Why `CONVEX_FAR` instead of infinity?** GPU fast math may not keep float infinities, and $10^{30}$ is beyond any
scene.

**Why pass the plane buffer as a parameter?** `Convex.hlsl` stays a pure function like `Quad.hlsl` and doesn't depend
on `SceneData.hlsl`'s globals.

## Verification

| Check | Result |
|---|---|
| Kernels | compile with no messages |
| Cornell spectral, ColorChecker, SodiumBox at 16 samples | byte-identical to cp-41 |
| Cornell RGB, BlackbodySweep | 1 and 2 pixels differ, each by one 8-bit level: float rounding in the recompiled kernels |
| A `TracedBox` in place of the short block's five quads, 64 samples | 601 of 518,400 pixels differ, one by more than 8 levels, all along the block's edges |
| `Prism.unity` | renders the prism with correct faces and shading |

A ray starting inside a solid isn't exercised yet, since nothing refracts until cp-43, whose glass prism tests it.

## Problems hit and fixes

- None.

## Shots to capture

- [ ] The prism in the Cornell box, then the path inspector on it once it's glass.
- [ ] The slab test on a 2D square: three rays, one through, one grazing a corner, one parallel.

## Explainers to build (Manim)

- A ray crossing a square's four lines, the entries in one color and the exits in another, the interval shrinking to
  nothing for the corner graze.
