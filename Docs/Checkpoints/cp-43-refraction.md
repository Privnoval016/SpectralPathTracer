# cp-43-refraction

Goal. Light that goes through things. Glass bends every ray by Snell's law, and past the critical angle it can't get
out at all and reflects back in. This checkpoint makes clear glass, the second delta BSDF, and puts it in the prism,
a furnace sphere and the classic mirror-ball and glass-ball Cornell box. Fresnel's partial reflection comes in cp-44.

Scenes. `Prism.unity`'s prism is glass. `Furnaces/FurnaceGlass.unity` has a glass sphere that must come out exactly 1.
`MirrorBox.unity` now has a glass ball where the short block was.

## What changed

1. **`GlassSurface`** (`Ior`, default 1.5) packs `MaterialType.Glass` and its IOR into `GpuMaterial.SurfaceParams.x`, a
   generic float4 each surface can fill (80 to 96 bytes). It appears in the Surface dropdown by itself.
2. **`SampleGlass`** in `Bsdf.hlsl` refracts with HLSL's `refract`, reflects when it returns zero (total internal
   reflection), and weights a crossing by $\eta^2$. `IsDelta` now includes glass, so NEE and suppression already
   behave as at a mirror. `SampleBsdf` takes the surface's front-face flag to know which way the ray crosses.
3. **The ray offset in Shade** now follows the side the bounce leaves toward, so a transmitted ray starts just inside
   the glass instead of just outside the face it crossed.

## The math

### Why light bends

Light travels at $v = c/n$ in a material. A wavefront crossing a boundary at an angle reaches it one end first, and
that end slows first, so the front pivots. In the time the end still in medium 1 moves one wavelength $\lambda_1$, the
end in medium 2 moves only $\lambda_1 n_1/n_2$, and the two right triangles on the boundary give Snell's law,

$$n_1 \sin\theta_1 = n_2 \sin\theta_2 .$$

The frequency is set by the source and never changes. The wavelength inside is $\lambda/n$, which is why the index can
depend on wavelength (dispersion, cp-46).

Air into glass ($n = 1.5$) at $60^\circ$: $\sin\theta_2 = 0.866/1.5 = 0.577$, so $\theta_2 = 35.3^\circ$.

### Total internal reflection

Leaving glass, $\sin\theta_2 = n_1\sin\theta_1/n_2$ can exceed 1, and then no outgoing direction exists. All the light
reflects, with no loss, past the critical angle

$$\sin\theta_c = \frac{n_2}{n_1}, \qquad \theta_c = 41.8^\circ \text{ for glass}, \quad 24.4^\circ \text{ for diamond } (n = 2.42).$$

At $50^\circ$ inside glass, $\sin\theta_2 = 1.15$: trapped. Fresnel's partial reflection (cp-44) happens below
$\theta_c$, and its transmitted share falls to exactly 0 at $\theta_c$.

### Snell in vector form

With $d$ the incoming unit direction, $n$ the unit normal facing it, $\eta = n_1/n_2$ and $\cos_i = -d\cdot n$, the part
of $d$ along the surface scales by $\eta$ and the normal part keeps pointing through with length $\cos_t$:

$$t = \eta\,(d + \cos_i\,n) - \cos_t\,n = \eta\,d + (\eta\cos_i - \cos_t)\,n, \qquad \cos_t = \sqrt{1 - \eta^2(1 - \cos_i^2)} .$$

A negative argument under the root is total internal reflection, and HLSL's `refract` returns the zero vector then.
For $d = (0.866, -0.5, 0)$ onto $n = (0, 1, 0)$ with $\eta = 1/1.5$: $t = (0.577, -0.8165, 0)$, $35.3^\circ$ from straight
down.

### Radiance inside glass

A crossing keeps power but squeezes directions into a narrower cone, so radiance changes by the ratio of the solid
angles. $L/n^2$ is what's conserved:

$$L_t = \left(\frac{n_t}{n_i}\right)^2 L_i .$$

Into glass radiance grows by 2.25. A camera path traces the light backward, so its weight multiplies by
$(n_i/n_t)^2 = \eta^2$ at each crossing: $1/2.25$ going in and $2.25$ coming out. For a closed object they cancel,
which is why a glass sphere in the white furnace comes out exactly 1, and why the furnace is a sharp test of the
factor.

### Which side

`ObjectNormal` is the outward normal and `FrontFace` is $n\cdot d < 0$, so a ray hitting a front face enters and one
hitting a back face leaves: $\eta = 1/n_{\text{glass}}$ entering and $n_{\text{glass}}$ leaving, with air outside.

### The new ray's origin

The offset that keeps a new ray from hitting the surface it starts on used to push toward the side the ray arrived
from. A refracted ray leaves on the other side, so it would start just outside the glass heading in and hit the same
face again. The offset now pushes toward the side the new direction goes, which is unchanged for every reflection.

## Free or built?
- **Refraction and total internal reflection** are tier 1. Snell's law and the critical angle are what a refracting BSDF does, in RGB or spectral.
- **The glass ball's caustic on the floor** is tier 1 as geometry. Light focused by glass is just paths, but camera paths find it only by luck, so a clean image needs tier 4 light tracing (cp-53).

## Decisions

**[Learn] Why does light bend?** The wavefront slows and pivots. Right. Nothing attracts it (the bend reverses going
out), random scattering would blur glass instead of leaving it clear, and the frequency stays fixed while the
wavelength shrinks.

**[Learn] Air into glass at $60^\circ$?** $35.3^\circ$. Right. $41.8^\circ$ is the critical angle, the deepest any ray
from air can go.

**[Learn] Inside glass at $50^\circ$?** All of it reflects back in. The answer given was half reflects and half leaves,
which is Fresnel's partial reflection below the critical angle. Past $41.8^\circ$ no outgoing direction exists, since
$1.5\sin 50^\circ = 1.15 > 1$, so the leaving share is exactly 0. Fibers and diamonds rely on it.

**[Learn] What happens to radiance entering glass?** It grows by $(1.5/1)^2 = 2.25$. Right. The cone of directions
narrows in two dimensions, so the factor is squared, and it reverses going out.

**[Decide] Where does the IOR live?** A generic `SurfaceParams` float4 that each surface fills in `Pack`. Glass uses x
now and Cauchy's second coefficient can go in y (cp-46). A dedicated field would grow the struct for every later
parameter, and a side table now is a whole buffer for one float. Longer data (Sellmeier's six coefficients, metal
$n, k$ tables) moves to the side tables planned for cp-45.

**[Learn] How does Shade know a ray is entering?** It hit the front face. The answer given was
$d\cdot\text{facing} > 0$, but `Facing` is defined to point against the ray, so that dot product is $-1$ at both faces
of a slab and the test is never true. Counting glass hits breaks on the first total internal reflection, and a path
flag is the medium tracking cp-62 needs anyway.

**[Learn] The refracted direction?** $\eta d + (\eta\cos_i - \cos_t)n$. The answer given was $\text{reflect}(d, n)/\eta$,
which points back to the incoming side ($(1.3, 0.75, 0)$ for the example) and isn't unit length. $d + (n_2 - n_1)n$
isn't unit and ignores Snell, and $\eta d$ alone loses the normal part. A follow-up check, $\eta$ at a back face, was
answered right: $1.5$, glass into air.

**[Decide] Which scenes?** The glass prism, a glass furnace, and a glass ball in MirrorBox, the classic mirror-ball and
glass-ball box.

**Why reuse the albedo fields as the glass's tint?** The same choice as the mirror: one set of fields means "how much
light it passes on", so tinted or measured glass works in both modes. Absorption that grows with thickness is cp-49.

## Verification

| Check | Result |
|---|---|
| Shaders | compile with no messages |
| Cornell spectral and RGB, ColorChecker at 16 samples | byte-identical to cp-42 |
| Glass furnace, RGB | every pixel exactly 1.00000, so the $\eta^2$ factors cancel |
| Glass furnace, spectral | the same numbers as the white furnace |
| Mirror, white and two-plane furnaces | unchanged |
| MirrorBox at 1024 samples | the room upside down through the glass ball and a bright caustic focused on the floor under it |
| MirrorBox with the old offset | the glass ball renders solid black |

A sphere never traps light by total internal reflection (by symmetry every ray inside meets the surface at the angle it
entered with), so the furnace doesn't exercise the reflect branch. The prism does: its slope faces show the floor by
total internal reflection.

## Problems hit and fixes

- The glass prism showed a black patch. Its base sat exactly on the floor plane, so a ray leaving through the base was
  offset below the floor and escaped. Lifting the prism 0.1 mm fixed it, the same coincident-surface lesson as cp-36's
  digits.

## Shots to capture

- [ ] The mirror-ball and glass-ball box at 1024 samples, and the broken offset next to it.
- [ ] The path inspector through the glass ball: in, across, out.
- [ ] The glass prism, light bending through it (all colors together until cp-46 splits them).

## Explainers to build (Manim)

- A wavefront of marchers crossing from pavement into mud at an angle, pivoting.
- The critical angle sweep: a ray inside glass tilting until it skims the surface and then reflects.
- A cone of directions narrowing as it enters glass, its radiance rising by $n^2$.
