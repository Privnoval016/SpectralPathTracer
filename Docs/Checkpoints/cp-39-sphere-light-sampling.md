# cp-39-sphere-light-sampling

Goal. Stop wasting the shadow rays aimed at sphere lights. cp-37 picked a point anywhere on a sphere's surface, so
every point on the far side, and most of the slanted rim, added nothing. Now NEE picks a direction inside the cone
the sphere fills as seen from the shaded point, so every sample lands on the side that can light it, all with the
same pdf.

Scene `SphereLamp.unity`: the Cornell box with its ceiling quad swapped for a 5 cm sphere lamp hanging 10 cm below
the ceiling.

## What changed

1. **`SampleSphereCone`** in `Lights.hlsl` picks a direction uniformly in the sphere's cone and finds the point it
   reaches with a closed form, so the point's normal comes for free.
2. **`SampleLightArea`** is cp-37's uniform point over the surface. It stays the quad's only method and the sphere's
   fallback when the shaded point is inside or on the sphere.
3. **`SampleLightPoint(light, shadedPoint, u)`** picks between them and keeps the one shape branch.
4. **`LightSample.Pdf`** is per steradian for every light. The area path converts with `AreaToSolidAngle`, so NEE
   just multiplies by the pick probability.
5. **`SphereLamp.unity`**, built by a script from CornellBox.

## The math

The numbers below use the scene's lamp seen from the ceiling right above it: $r = 5$ cm, $d = 10$ cm,
so $r/d = 0.5$.

### How much of a sphere a point can see

A sight line from $x$ that just grazes the sphere touches it where the radius is perpendicular to the line. So $x$,
the center $c$ and the touching point make a right triangle with hypotenuse $d$ and leg $r$, and the angle $\alpha$
at the center has $\cos\alpha = r/d$. The visible part is the cap within $\alpha$ of the direction toward $x$, with
area $2\pi r^2(1 - \cos\alpha)$, so the fraction is

$$\frac{1 - r/d}{2}.$$

That is 25% from the ceiling, 8% from a wall 1 cm away, and only approaches a half far away (the space station, 400
km up, sees about 3% of the Earth). A uniform point on the whole surface wastes the rest, and the waste is worst close
to the lamp, which is where it gives the most light.

### The cone's solid angle

The sphere fills a cone of half-angle $\theta_{\max}$ with $\sin\theta_{\max} = r/d$. With
$d\omega = \sin\theta\,d\theta\,d\phi$,

$$\Omega = \int_0^{2\pi}\!\!\int_0^{\theta_{\max}} \sin\theta\,d\theta\,d\phi = 2\pi(1 - \cos\theta_{\max}),$$

0.842 sr for the lamp from the ceiling. A uniform direction in the cone has the constant pdf $1/\Omega$.
$\pi\sin^2\theta_{\max}$ (0.785 sr here) is the projected solid angle $\int\cos\theta\,d\omega$, the denominator of a
cosine-weighted pdf, and would make the light 7% too dark here and half as bright at the surface.

### Uniform directions in the cone

Since $d\omega = -d(\cos\theta)\,d\phi$, equal steps of $\cos\theta$ hold equal solid angle (Archimedes' hat-box
theorem, the same reason `SampleUniformSphere` takes $z = 1 - 2u$). So

$$\cos\theta = 1 - u_1(1 - \cos\theta_{\max}), \qquad \phi = 2\pi u_2 .$$

At $\theta_{\max} = 90^\circ$ this is the uniform hemisphere of `SampleUniformHemisphere`. A uniform point on a disk
lifted onto the hemisphere is the cosine-weighted `SampleCosineHemisphere` instead. Uniform in $\cos\theta$ means
uniform over solid angle, and uniform on the disk means cosine-weighted.

### From a direction to the point

In the triangle $x$, $c$, $y$ the side opposite the angle $\theta$ at $x$ is $r$ and the side $xc$ is $d$. The law of
sines gives the angle $\gamma$ at $y$, $\sin\gamma = d\sin\theta/r = \sin\theta/\sin\theta_{\max}$, and $\gamma$ is
obtuse for the near intersection. The angle at the center is $\alpha = \pi - \theta - \gamma$, so

$$\cos\alpha = \frac{\sin^2\theta}{\sin\theta_{\max}} + \cos\theta\sqrt{1 - \frac{\sin^2\theta}{\sin^2\theta_{\max}}} .$$

The point is $y = c + r\,n$ with $n$ the unit vector at angle $\alpha$ from the axis back toward $x$, and $n$ is the
light's normal there. At the rim the square root goes to zero smoothly, where a ray-sphere test would have a
discriminant near zero that rounding can push negative.

### Precision for small cones

For a far lamp, $\sin^2\theta_{\max} = 10^{-8}$ makes $1 - 10^{-8}$ round to exactly 1 in float, so
$1 - \cos\theta_{\max}$ cancels to 0 and the pdf is infinite. The code never subtracts nearly equal numbers:

$$1 - \cos\theta_{\max} = \frac{\sin^2\theta_{\max}}{1 + \cos\theta_{\max}}, \qquad s = u_1(1 - \cos\theta_{\max}), \qquad \sin^2\theta = s(2 - s).$$

### One estimator for every light

NEE's sample is $\beta f L_e \cos\theta_x / (p_\omega P(\ell))\,V$ as in cp-37. Now every light hands back
$p_\omega$ directly: $1/\Omega$ from the cone, or $p_A d^2/\cos\theta_y$ from the area path.

## Free or built?
- **Sphere lamp lighting** is tier 4. Cone sampling changes no look. It only stops shadow rays from landing on the half of the sphere that cannot light the point.

## Decisions

**[Learn] What fraction of a sphere can a point at distance $d$ see?** $(1 - r/d)/2$. The answer given was $r/d$,
which runs the wrong way at both ends: it says a point on the surface sees all of the sphere when it sees none past
its tangent plane, and that a far point sees none when it sees almost half. A half is only the far limit, and
$(r/d)^2/4$ is a size on screen, not a part of the surface.

**[Learn] What solid angle does the cone cover?** $2\pi(1 - \cos\theta_{\max})$. The answer given was
$\pi\sin^2\theta_{\max}$, which is the projected solid angle, 7% smaller at $30^\circ$ and half at the surface, so the
lamp would come out too dark up close. $\pi r^2/d^2$ is the same number, the far-field approximation, and
$4\pi r^2/d^2$ counts the back and the rim as if they faced the point.

**[Learn] How should $\theta$ be drawn for uniform directions in the cone?** $\cos\theta = 1 - u(1 - \cos\theta_{\max})$.
The answer given was $\sin\theta = u\sin\theta_{\max}$, which puts 51.8% of samples within $15^\circ$ of the axis of a
$30^\circ$ cone where the true share is 25.4%, so with the constant pdf the lamp's middle would count double.
$\theta = u\theta_{\max}$ also crowds the axis (50%), and $\theta = \sqrt u\,\theta_{\max}$ is only right for tiny
cones.

**[Decide] What does NEE do inside or touching a sphere light?** Fall back to area sampling, which is correct at any
distance and only noisier in a rare case. Skipping NEE would make the light vanish through cp-37's suppression flag,
and clamping the distance would sample the wrong cone and bias it.

**[Learn] Check: with $\theta_{\max} = 90^\circ$, which distribution is $\cos\theta = 1 - u$?** The uniform
hemisphere. The answer given was a uniform disk lifted onto the hemisphere, which is the cosine-weighted sampler: it
puts 25% of directions within $30^\circ$ of the axis where the uniform hemisphere puts 13.4%. Every band of equal
height on a hemisphere has equal area, so uniform height is uniform area.

**[Learn] What goes wrong for a far lamp with $\sin^2\theta_{\max} = 10^{-8}$?** The cone collapses. Right. $1 - 10^{-8}$
rounds to 1, so the pdf is infinite and the light is lost. $10^{-8}$ itself is fine in float, $d^2$ is nowhere near
overflow, and the axis direction still hits the sphere.

**[Decide] How does a direction become the point on the sphere?** The closed form from the triangle, which stays
accurate at the rim and gives the normal for free. A ray-sphere intersection is familiar math, but at the rim its
discriminant is near zero and rounding can make the ray miss the sphere it was aimed at.

**[Decide] How should `SampleLightPoint` report its pdf?** Always per steradian. NextEvent has one path, and Ch7's MIS
compares light and BSDF pdfs in the same unit. A flag would make every reader branch on the unit, the type switch the
cp-37 review banned, and separate functions per shape would move the shape branch out of `Lights.hlsl`.

**[Learn] Check: a wall point 1 cm from the lamp's surface ($d = 6$ cm). What fraction of area samples could reach
it?** About 8%, $(1 - 5/6)/2$. The answer given was about 42%, $r/d$ halved. A point that close sees a small patch,
like the space station seeing about 3% of the Earth from 400 km. The 50% and 83% options both have the visible part
growing as the point gets closer, which is backwards.

**[Decide] Which scene shows it?** `SphereLamp.unity`, the Cornell box with the quad lamp swapped for the sphere, so
the only change against cp-37 and cp-38 is the lamp's shape. Orbs near walls would show the near-field gain more but
need more layout and mix in cp-38's selection. Adding a sphere to ManyLights would change cp-38's scene and reference.

**[Decide] A setting to switch area and cone sampling?** No. Outside the sphere the cone is never worse, so area
sampling stays only as the inside fallback, and the before and after for the video come from this checkpoint's
captures.

## Verification

Spectral, 960 by 540, 16 bounces. The sphere lamp measured in round 2 was added in memory, and the saved
`SphereLamp.unity` renders byte-identical to it.

| Check | Result |
|---|---|
| Shaders | compile; only the two warnings from before |
| Cornell RGB, Cornell spectral, ColorChecker at 16 samples | byte-identical to cp-38, since quads take the same path in the same order |
| SphereLamp at 64 samples, relMSE against its 2048-sample reference | area 0.0349, cone 0.0075: **4.7 times less** |
| Sphere lamp at 1024 samples, area over cone | whole image 1.0000 in every channel, 48 blocks 0.994 to 1.004 |
| Both furnaces | mean off by 0.00002 and 0.00018, unchanged |

The reference is a cone render, so the cone run shares its first 64 samples and reads a few percent optimistic. The
gain is largest on the ceiling above the lamp and the back wall behind it, the close surfaces where area sampling
wasted the most.

## Problems hit and fixes

- None in the code. A first scene comparison differed because the capture helper pins 4 bounces while the test used
  16. At 16 bounces the scene and the test are byte-identical.

## Shots to capture

- [ ] SphereLamp at 16 samples, area against cone, the ceiling above the lamp going from speckle to a smooth hotspot.
- [ ] A shaded point with the sphere's visible cap highlighted, and uniform surface points mostly landing outside it.

## Explainers to build (Manim)

- The right triangle of a grazing sight line, the visible cap shrinking as the point moves in.
- Equal-height bands on a hemisphere with equal areas, against the same bands' shadows on a disk.
- The triangle $x$, $c$, $y$ with $\theta$, $\gamma$ and $\alpha$ marked.
