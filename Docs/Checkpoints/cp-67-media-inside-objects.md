# cp-67-media-inside-objects

Goal. Fog that lives inside glass, such as milk in a tank of water or a cloudy gem, while PrismOnBlack's haze still stays
out of its prism. It completes Ch8. cp-63a had already kept fog out of glass with a path flag. This checkpoint lets a
volume choose which side of glass it fills.

## What changed

1. **`VolumePlacement`** on `FogVolume`: OutsideGlass (the default, so every earlier scene is unchanged), InsideGlass or
   Anywhere. It's stored in `GpuVolume`'s first padding float.
2. **Every fog query takes "inside glass or not"**:
   - `OpticalDepths`, `Transmittance` and `SampleScatter` skip volumes on the other side (`VolumeApplies`).
   - Path segments use the path's in-glass flag (`InGlass(path)`).
   - Fixed segments (NEE's shadow rays, camera connections, joins) use the flag of the vertex they start from.
   - `PathFlightWeight` no longer returns 1 inside glass. It looks up the fog that lives there.
3. **`Materials/Glass/Water`**: $n_d = 1.333$, $V_d = 55.8$, by Abbe number.
4. **`Scenes/Showcases/Fog/MilkyTank.unity`**, built from RayleighTank: a 0.5 by 0.5 by 2 m water box, filled with "milk"
   that lives inside glass ($\sigma_{550} = 1.2$, albedo 0.98, $g = 0.3$, wavelength exponent 2.5), the white beam through its
   length onto the screen.

## The math

### The Tyndall effect

Milk's fat and protein droplets are small enough that they scatter short wavelengths more strongly, gentler than Rayleigh's
$\lambda^{-4}$ (an exponent of about 1 to 3). It's the same process as RayleighTank: the side sees the scattered, bluish
light, and the far end sees what's left, orange. It's the classroom "sunset in a glass of water".

### How light reaches fog inside glass

| Strategy | Inside the tank |
|---|---|
| NEE | A shadow ray is a straight line, but real light bends at the wall. The wall is delta, so the straight line carries no light, and glass counts as a blocker. |
| Light tracing's camera connection | Also crosses the wall, so also blocked. |
| Camera paths | Refract in through the wall and scatter, but they only find the lamp if a bounce refracts out exactly onto it. |
| Joins | A camera vertex and a light vertex both inside the tank join with a segment that stays inside the water. This works. |

The milk's glow therefore comes almost entirely from joins, BDPT's noisiest strategy, and the image stays grainy until
thousands of samples. "Bending" a shadow ray through the wall onto the lamp would need specular manifold sampling, a research
technique we don't have.

### Fixed segments and the flag

A shadow ray, camera connection or join starts at a vertex whose side of the glass is known. If the segment stays on that
side, its fog is that side's fog. If it leaves, it crosses the glass and is blocked anyway. So the starting vertex's flag is
always right.

### The limit: glass inside glass

The flag flips at every crossing, so it only knows parity. A marble in the water reads as outside glass after two crossings.
It would fill with the room's haze and lose the water's milk. Nested media need priorities or a medium stack (the roadmap's
"priorities"), which aren't done.

## Free or built?
- **Milky glow of the Tyndall tank** is tier 3 for its bluish color, since $\sigma(\lambda)$ falls with wavelength. The orange spot follows from the same number.
- **Fog inside glass** is tier 4 machinery. We built the volume handling that lets haze live inside a refracting object.

## Decisions

**[Learn] Milk in water glows bluish from the side and transmits orange: why?** Small particles scatter blue more (right). It's
the Tyndall effect, the same as RayleighTank.
- *Absorbing blue* would darken it. Milk barely absorbs, which is why it's white.
- *Refraction* changes directions at the walls, not which colors scatter.
- *A tinted glass* would color the whole view the same way.

**[Learn] NEE from inside the milk toward the lamp outside?** Blocked by the wall. The answer given was that it refracts toward
the lamp.
- *Why blocked:* NEE's shadow ray is a straight line, and light bends at the wall. Glass blocks shadow rays.
- *Refracting toward the lamp* means solving for the exact point on the wall, which is specular manifold sampling, not NEE.
- *Reaching it dimmed or unchanged* would let light cross a refracting surface in a straight line.

**[Learn] A marble in the milk: what does the flag get wrong?** The marble counts as outside glass (right). The flag is parity,
so two crossings read as outside.

**[Decide] How does a volume say where it lives?** A placement setting (recommended, chosen).
- It gives milky water and cloudy gems while PrismOnBlack stays as it is.
- *Medium priorities* would handle nesting but touch every glass crossing and add path state.
- *Inside whatever glass it overlaps* would break PrismOnBlack's haze.

**Decisions made without asking, recorded for the video:**

- **OutsideGlass as the default**, so the change is invisible to every existing scene.
- **Fixed segments take the starting vertex's flag**, since any segment that would change sides is blocked.
- **The milk's exponent 2.5**, between haze and Rayleigh, for a clearly bluish glow and an orange spot.
- **The milk volume matches the water box exactly.** The fog only counts inside glass, so a slightly larger volume would work
  just as well.
- **4096 samples for the spectral still**, because only joins light the milk.

## Problems hit

- **An eval stopped halfway** while building the scene (a null reference right after the recompile). Rerunning the second
  half finished it.
- **The milk is grainy** even at 1024 samples, for the reason above.

## Verification

| Check | Result |
|---|---|
| Compile, 14 kernel files, console | clean |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| Light furnace | passes |
| MirrorBox BDPT | 56 pixels off by one 8-bit level (float rounding in the recompiled kernels) |
| FogBeamFloor BDPT | the image's sum equal to cp-62's to $2\times10^{-9}$ |
| MilkyTank spectral, BDPT, 4096 samples, 8 bounces (430 s) | the milk glowing bluish in the water tank, the spot on the screen orange |
| MilkyTank RGB, 2048 samples | the same bluish glow and a paler orange spot, as in RayleighTank (a smooth spectrum suits three channels) |

Stills: `Recordings/Stills/milky-tank-spectral.png` and `milky-tank-rgb.png`.

## Shots to capture

- [ ] The tank from the side, then looking at the screen's spot.
- [ ] Milk added drop by drop: $\sigma$ swept from 0 in movie mode, the water clouding blue and the spot turning orange.

## Explainers to build (Manim)

- A shadow ray from inside the tank hitting the wall and stopping, against the real light path bending at the wall.
- The parity flag flipping as a path enters the water and then a marble.
