# cp-78-slow-motion-light

Goal. Light in slow motion, proposal demo #5. Every lamp emits a pulse at time 0, and a frame keeps only the light that has
traveled a chosen distance. Sweeping that distance makes a movie of light moving through a scene. This merges the roadmap's
cp-78 to cp-81 (time of flight, time bins, the pulse emitter and the slow-motion hero) and completes Ch11, the last feature
chapter.

## What changed

1. **`LightPulse`**, a scene component with three settings:
   - `Elapsed`: meters light has traveled since the pulse, which Timeline animates;
   - `Window`: meters of travel gathered around that moment;
   - `AtCamera`: count the last leg to the camera, the raw arrival time, instead of when light reaches each point.

   `LightPulse.Active` is the enabled one.
2. **`PulseGate`**, a small immutable value that `RenderParams` carries and compares. A change restarts accumulation like any
   other parameter. While it's on, `RenderParams` forces Strategy Light Tracing.
3. **Four frame constants**: `_Pulse`, `_PulseElapsed`, `_PulseWindow` and `_PulseAtCamera`. The constant buffer grows from
   272 to 288 bytes.
4. **`Shaders/Include/Paths/TimeOfFlight.hlsl`**:
   - `GroupIndex`: $n_g = n - \lambda\,dn/d\lambda$ per lane, from the glass's index table;
   - `AddFlightTime`: adds a segment's length times $n_g$ inside glass, or times 1 elsewhere;
   - `PulseGate`: 1 for lanes inside the window, 0 for the rest.
5. **ShadeLight and GenerateLight**:
   - every light-path segment adds its time;
   - every camera connection is multiplied by the gate;
   - crossing into glass records the glass's material in the path's reserved `MediumId`.
6. **`SurfaceHit.MaterialIndex`**, so a path knows which glass it entered.
7. **`Scenes/Demos/SlowMotionLight.unity`**, built from PrismOnBlack:
   - two white beams 12 cm apart in haze, one through a 30 by 8 cm SF11 slab, 30 cm thick along the beam;
   - a top-down camera;
   - a `LightPulse` with a 4 cm window;
   - a 5 s Timeline (`PulseSweep`, Elapsed 0.2 to 1.5 m) on an inactive `Movie` object.

## Free or built?

- **Time** is tier 4. Renderers treat light as arriving instantly, so we built a clock into the light paths.
- **The pulse slowing in glass and splitting into colors** is free once time exists. It comes from the same $n(\lambda)$ that
  makes the prism's rainbow (tier 3), through its slope.
- **RGB's pulse** runs at $c/n_d$ and stays white. Its glass has one index, so it has no slope and no group index.

## The math

### Group velocity

A pulse is an envelope of many waves. The waves inside glass move at $c/n$, but the envelope moves at the group velocity
$c/n_g$, with

$$n_g = n - \lambda \frac{dn}{d\lambda}$$

Since $n$ falls with wavelength, $n_g > n$, and the difference is largest for blue. For N-SF11 (Sellmeier):

| $\lambda$ | $n$ | $n_g$ | Delay after 0.3 m, $0.3(n_g - 1)$ |
|---|---|---|---|
| 450 nm | 1.8192 | 2.0024 | 0.3007 m |
| 550 nm | 1.7912 | 1.8967 | 0.2690 m |
| 650 nm | 1.7766 | 1.8479 | 0.2544 m |

So the glass pulse comes out about 27 cm behind the air pulse, and its red end leads its blue end by 4.6 cm.

`GroupIndex` takes the slope from the index table by a central difference 2.5 nm on each side.

### Time is a distance

Time is measured in meters of travel in air, so $c = 1$. That's also the "exaggerated speed of light": a 5 s movie covering
1.3 m shows light about $10^9$ times slower than real.

### Which time a frame shows

- **Unwarped (the default):** the time light reaches each point, the lamp-to-point path. The pulse is a shell moving out from
  the lamp, which is what people expect.
- **Raw (`AtCamera`):** the time light reaches the camera, which adds the last leg. Points that light up together lie on an
  ellipsoid with the lamp and the camera as foci, so far points light up late. That's what a real femto-photography camera
  records.

### Why only light tracing

1. The demo's light is a collimated beam, which only light paths can carry.
2. A light path starts at the lamp at time 0 and carries its own elapsed time.
3. MIS blends strategies assuming they all estimate the same image. Timing some and not others would break the weights, so
   the pulse forces pure light tracing, which is complete on its own.

The cost: light tracing can't see delta surfaces themselves, so the pulse inside the glass slab isn't visible.

## Decisions

**[Learn] How fast does a pulse cross SF11, and does every color keep up?** At $c/n_g$, and blue falls behind (right). One
more detail: the slab delays blue more than red, so the pulse comes out stretched, red first.
- *$c/n$, all colors together* is the speed of the waves inside the envelope, not of the envelope.
- *Faster than $c/n$*: the envelope is slower in normal glass, since $n_g > n$.
- *$c$, the pulse doesn't slow*: energy travels with the envelope, at $c/n_g$.

**[Learn] In a raw time-of-flight frame, which points light up together?** An ellipsoid with the lamp and the camera as foci
(right). The time adds the lamp-to-point and point-to-camera distances.
- *A sphere around the lamp* is the unwarped view, after the last leg is removed.
- *A sphere around the camera* ignores the lamp-to-point leg.
- *A plane facing the camera* would be a depth slice, which isn't what a pulse makes.

**[Decide] Which time should a frame show?** A toggle for both (chosen). `AtCamera` off is the unwarped view, on is the raw
one. The talk can show the raw view, then unwarp it.

**[Decide] Which strategies respect the window?** Light tracing only (chosen). The learner asked whether it's the best one to
time. It is, for the three reasons above.

### Decisions made without asking

- **One window per frame, no chunked time bins.** Movie mode already renders frame by frame, so each frame's window comes from
  the Timeline. Bins would only help render many moments at once.
- **A box window.** Light inside it counts fully, outside not at all. A smoother window would soften the pulse's edges.
- **Time lives in the path's reserved `Time` float4, and the glass in the reserved `MediumId`.** Both were reserved since Ch2,
  and neither changes the path state's size.
- **The glass's material is recorded when a path crosses into it.** Air and fog count as $n_g = 1$, and thin films and other
  materials are ignored.
- **A race between two beams** instead of one beam through a slab. Without a reference, a delay is invisible.
- **A slab 30 cm thick**, so the delay (27 cm) and the color spread (4.6 cm) are both larger than the 4 cm window.
- **The fog stays outside glass**, as in PrismOnBlack. Light tracing couldn't show fog inside the slab through its delta faces
  anyway.

## Problems hit

- None in the renderer.
- **The BeamFloor check's first number looked half as bright as it should.** It wasn't a bug. The beam's aperture is 20 cm
  tall and tilted, so its rays reach the floor over 11.5 cm of distance, and a 5 cm window catches 43.3% of them.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console after rendered frames | clean |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| BeamFloor, Light Tracing, no pulse | runs, no Metal errors |
| BeamFloor, pulse at the beam's 1.1547 m, 5 cm window | mean 0.00130, exactly $0.433 \times 0.00300$ (the window's share of the aperture's 0.1155 m spread) |
| The same, 20 cm and 10 m windows | 0.00300, the full image |
| Windows 10 cm early and late | 0 |
| Raw time (`AtCamera`) at 1.1547 + 1.957 m (the spot's distance to the camera) | the spot, mean 0.00061 |
| Raw time at 1.1547 m | 0 |
| SlowMotionLight at 1.2 m | air pulse at $x = 0.6$, glass pulse red end near the predicted $x = 0.346$ and blue end near $x = 0.299$, within the window |
| SlowMotionLight at 0.5 m | the air pulse at $x = -0.1$, and the slab's Fresnel reflection travelling back at $x \approx -0.2$ |
| SlowMotionLight RGB at 1.3 m | the glass pulse white, compact and about 3.5 cm ahead of spectral ($n_d = 1.78$ against $n_g \approx 1.90$) |
| Timeline | Elapsed 0.2, 0.85 and 1.5 m at 0, 2.5 and 5 s |
| Stills, 512 samples, 1280 by 720 | about 50 s each |

Stills in `Recordings/Stills/`: `slow-motion-spectral-0.5m.png`, `-0.9m`, `-1.3m` and `slow-motion-rgb-1.3m.png`.

## Shots to capture

- [ ] The 5 s race, recorded with the Movie object (150 frames at 512 samples, about 2 hours).
- [ ] The same moment in RGB and spectral: white and too fast against stretched and late.
- [ ] `AtCamera` toggled on one frame: the raw view against the unwarped one.

## Explainers to build (Manim)

- Many waves adding into an envelope, the waves sliding through it at $c/n$ while it moves at $c/n_g$.
- $n(\lambda)$ and its tangent, and $n_g$ read off where the tangent meets $\lambda = 0$.
- An ellipsoid of equal total path with the lamp and the camera at its foci.
