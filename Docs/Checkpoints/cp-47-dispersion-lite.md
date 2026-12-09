# cp-47-dispersion-lite

Goal. The first "RGB can't" shot. Looking through a glass wedge at bright bars on black, the spectral renderer splits
every bar into a rainbow, while the RGB half of the split screen shows the same bars bent but white, because RGB glass
has one index.

Scene `BacklitPrism.unity`: a dark room whose only light is a panel of fifteen white emissive bars on black, 1.8 m from
the camera, with a 30-degree flint wedge covering the left half of the view. Turn on split screen and put the divider
through the wedge (Split Position about 0.25).

## What changed

1. **`TracedPrism.ApexAngle`** (default 60, so `Prism.unity` keeps its planes up to float rounding). The triangle is now
   isosceles: base `Side`, slopes leaning out by half the apex angle, every face at the inradius.
2. **Materials.** `Glass/FlintGlass.asset` (Cauchy $A = 1.60$, $B = 0.012\ \mu\text{m}^2$), and `Backlit/BacklitBar`
   (white, emission 1) and `Backlit/BacklitBacking` (black).
3. **`BacklitPrism.unity`**, built by a script from CornellBox with the box removed and a black sky.

No renderer code changed: the shot uses cp-46's dispersion as is.

## Why this setup

A camera ray here enters the wedge, refracts by its hero wavelength's index, leaves, and hits a bar directly. Glass is a
delta, so the bar's emission counts at that hit (cp-41's suppression exception), and nothing depends on a lucky bounce.
It converges in a few hundred samples. Light passing through glass onto a diffuse screen, the other way to show a
spectrum, is a caustic that only lucky bounces find (cp-50, then Ch7).

Fringes need contrast. cp-46's prism sat in the Cornell box's soft light, which reaches it from every direction, so
the color fans overlapped back into white. Sharp bright edges against black give each wavelength a different place to
land.

## The math

### Why a 30-degree wedge

An equilateral prism of flint ($n \approx 1.64$) turns rays by
$\delta_{\min} = 2\arcsin(n\sin 30^\circ) - 60^\circ \approx 50^\circ$ at minimum deviation, so the view through it is of
something 50 degrees away and can't sit beside the direct view of the same bars. A thin prism of apex angle $A$
deviates by about $(n - 1)A$ and spreads colors by about $\Delta n\,A$:

$$\delta \approx 0.64 \times 30^\circ \approx 19^\circ, \qquad \Delta\delta \approx 0.031 \times 30^\circ = 0.93^\circ ,$$

which is 1.6 cm at 1 m, several pixels per fringe. The rendered fringes came out wider than this estimate, since the
camera looks through the wedge well away from minimum deviation, where dispersion grows.

### The isosceles prism

With base width $b$ and apex angle $\alpha$, the height is $H = \frac{b/2}{\tan(\alpha/2)}$ and each slope is
$s = \frac{b/2}{\sin(\alpha/2)}$ long. The inradius is twice the area over the perimeter,

$$r = \frac{bH}{b + 2s},$$

and the slopes' outward normals are $(\pm\cos\tfrac{\alpha}{2}, \sin\tfrac{\alpha}{2}, 0)$. At $\alpha = 60^\circ$ these give
$r = b/(2\sqrt3)$ and $(\pm\cos 30^\circ, \sin 30^\circ, 0)$, the equilateral planes from cp-42.

### The flint glass

$n(450) = 1.60 + 0.012/0.2025 = 1.659$ and $n(650) = 1.60 + 0.012/0.4225 = 1.628$: three times crown glass's spread, close
to a dense flint's. cp-48 replaces it with catalog Sellmeier data.

## Free or built?
- **Rainbow fringes through the wedge** are tier 3. cp-46's $n(\lambda)$ does all the work, and no renderer code changed in this checkpoint.
- **White bars in the RGB half** come from a missing model. RGB glass has one index, so all three channels travel one path and there is nothing to split.
- **The faint ghost reflection near the wedge's top** is tier 1. It is Fresnel reflection off the back face, and real wedges show it too.

## Decisions

All in scene-craft mode, each with the recommended option chosen.

**[Decide] What does the camera see through the prism?** White bars on black. Every bar gives two edges and so a full
fringe pair, a single slit gives one feature, and a checkerboard's vertical edges stay white since the wedge only
disperses vertically.

**[Decide] How is the prism framed?** Covering half the view, so the same bars appear sharp and white beside it and
fringed through it.

**[Decide] Which glass?** A dense-flint-like Cauchy glass, wide enough fringes to read. Crown glass gives fringes a
few pixels wide, and an exaggerated glass would be no real glass.

**[Decide] What's around it?** A dark room with the panel the only light, for maximum contrast at the edges.

**[Decide] A 60-degree prism shifts the view by 50 degrees. How to keep the half-view?** Give `TracedPrism` an apex
angle and use a 30-degree wedge. Moving the panel off-axis or filling the view would lose the side-by-side reference.

**Why bars across the wedge's axis?** A prism bends light only in the plane of its triangle, so only edges parallel to
its length fringe. The wedge's length runs left to right and the bars are horizontal.

**Where should the divider go?** Through the wedge, about a quarter of the width. At the default 0.5 it lands on the
wedge's edge, so the RGB half shows the glass and the spectral half shows only the direct view.

## Verification

| Check | Result |
|---|---|
| Compile | 0 errors |
| `BacklitPrism.unity` spectral, 512 samples | every bar seen through the wedge splits into a rainbow, blue above and red below; the direct half stays white |
| Split screen at 0.25 | RGB bends the bars through the glass but keeps them white; spectral fans them out |
| A faint gray sliver near the wedge's top in both modes | path inspector: rays entering the front face, reflecting off the back face by Fresnel and leaving, a ghost reflection real wedges show too |
| Renderer code | unchanged |

## Shots to capture

- [ ] The split screen with the divider dragged slowly across the wedge, the rainbow appearing and vanishing.
- [ ] The path inspector on a fringe: four wavelengths up to the wedge, one after.

## Explainers to build (Manim)

- A ray entering a wedge and splitting into a fan of colors that lands on a dark panel in a sequence of edges.
