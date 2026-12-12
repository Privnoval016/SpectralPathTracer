# Scenes

Every scene, grouped by purpose. To use one, open it, apply its listed settings to the `PathTracerSettings` asset, and let it accumulate. Each scene's checkpoint devlog in `Docs/Checkpoints/` has the full story. Timeline assets (`.playable` and `.anim`) live beside the scenes they animate, and `Prefabs/CornellBox.prefab` holds the Cornell box (cp-10).

The last column says what is free and what was built. Tier 1 is free from path tracing. Tier 2 is free from spectral transport, using data alone. Tier 3 needs one wavelength-dependent number in a material, such as $n(\lambda)$ or $\sigma(\lambda)$, and the effect then appears on its own. Tier 4 is built on purpose, either for wave physics that rays don't carry or as machinery that makes an effect findable or viewable.

## Demos

The presentation's shots. Each one compares RGB against spectral, in split screen unless noted.

| Scene | What it shows | Settings | Checkpoint | Free or built |
|---|---|---|---|---|
| `Demos/PrismBeam` | Proposal demo #1. A white beam split into a rainbow on a screen. RGB shows one white line. | Strategy Sum or MIS, Gamut Mapping on, Split Axis Horizontal | cp-56, cp-57a | Tier 3: $n(\lambda)$, tier 4: beam |
| `Demos/DiamondVsGlass` | Proposal demo #2. A round brilliant diamond above the same cut in crown glass: brilliance and fire against a dull stone. `GemTurntable` spins them for movie mode. | Max Bounces 64, Gamut Mapping on, exposure +1, Split Axis Vertical | cp-70, cp-57a | Brilliance tier 1, fire tier 3 |
| `Demos/GemLineup` | A loose cluster of cut stones on a glossy black floor in the photographed studio: diamond (n_d 2.4175, V_d 55.3), ruby and sapphire (corundum, 1.766 and 72), emerald (beryl, 1.577 and 60) and amethyst (quartz, 1.544 and 70), the colored ones tinted by absorption over 10 cm. Each stone rests on the floor at its lowest point, and some lie on their sides. The inactive `Movie Mode` object films `GemClusterTurn.playable`, the whole cluster turning once in 12 s. | Strategy MIS, Max Bounces 32, exposure 0 | look-dev | Brilliance tier 1, fire and color tier 3 |
| `Demos/TwoPrisms` | Newton's recombination. A second, reversed prism turns the rainbow back into white. | Strategy Sum or MIS, Gamut Mapping on, Split Axis Horizontal | cp-57 | Tier 3: $n(\lambda)$, tier 4: beam |
| `Demos/TwoPrismsOnBlack` | Newton's two prisms in the PrismOnBlack look, seen from above. The second SF11 prism is the first turned 180 degrees about a point 7.5 cm along the rainbow's center ray, so every color leaves parallel to the incoming beam as a ribbon about 3 cm wide. The second prism undoes the bending but leaves the spread. RGB shows one white beam through both. | Strategy MIS, Max Bounces 8, Gamut Mapping on, exposure +3 | look-dev | Tier 3: $n(\lambda)$, tier 4: beam |
| `Demos/PrismOnBlack` | The classic prism on black. An SF11 prism at minimum deviation (look-dev 2026-12-09: wider fan, 5 mm beam, the camera rolled so the triangle stands upright), with the white beam and the spectrum glowing in a thin haze. The render is physically exact, so the prism is a black silhouette. RGB shows one white beam. The two modes are shown as full frames side by side, since the spectrum runs diagonally. The beam hangs from a `Beam Pivot` on its entry point, so turning the pivot by $\theta$ sets the incidence to $62.8^\circ - \theta$. The inactive `Movie Mode` object films `BeamSweep.playable` (12 s). The beam sweeps out toward grazing ($80^\circ$), then down through total internal reflection, where violet leaves the fan first (below about $56^\circ$) and red last (about $49.5^\circ$) while the beam out of the base brightens, then back. About 3 hours at 256 samples per frame. | Strategy MIS, Max Bounces 8, Gamut Mapping on, exposure +3 | cp-63a, look-dev | Tier 3: $n(\lambda)$, tier 4: haze |
| `Demos/PrismOnBlackStaged` | The same shot with the album cover's outline, made from three thin glowing strips placed on the prism's top edges. The outline is staged and the glass does not produce it, and the closing slide labels it that way. It has the same `Beam Pivot` and `BeamSweep` movie, saved to `Recordings/Staged/BeamSweep/`. | Strategy MIS, Max Bounces 8, Gamut Mapping on, exposure +3 | look-dev | Staged prop, tier 3: $n(\lambda)$ |
| `Demos/GratingProjection` | Proposal demo #4. The white beam on a reflection grating (straight grooves 1.6 $\mu$m apart) throws a white order 0, a compact first-order rainbow and a wide, dimmer second order onto each side of a wall. RGB shows three colored lines per order. | Strategy MIS, Max Bounces 8, Gamut Mapping on, exposure +3, Split Axis Horizontal | cp-76 | Tier 4: grating BSDF, light tracing |
| `Demos/LightSources` | Proposal demo #3. A still life (CC0 fruit, a bowl, a vase and the ColorChecker) under ten lamps: daylight, a 2700 K bulb, fluorescents, LEDs, sodium, mercury and a 532 nm laser. Under sodium the spectral frame is one hue, while RGB keeps a red apple. L switches lamps in Play Mode, and the inactive `Movie` object holds a 15 s Timeline that cycles them. | Split Axis Vertical, Max Bounces 8, Gamut Mapping on | cp-77 | Tier 2: measured spectra |
| `Demos/SlowMotionLight` | Proposal demo #5. Two white beams race a light pulse through haze, one through a 30 cm SF11 slab. The glass pulse comes out about 27 cm behind and spread into a rainbow, red first. RGB's pulse stays white and runs too fast. A `LightPulse` sets the moment (Elapsed), and a 5 s Timeline on the inactive `Movie` object sweeps it. | Light Tracing (forced by the pulse), Max Bounces 8, Gamut Mapping on, exposure +3 | cp-78 | Tier 4: time of flight, tier 3: $n(\lambda)$ |

## Showcases

One feature per scene, in the order the renderer gained them.

### Color

| Scene | What it shows | Checkpoint | Free or built |
|---|---|---|---|
| `Showcases/Color/CornellBoxMeasured` | The Cornell box with its measured spectra instead of RGB colors | cp-28 | Tier 2: measured spectra |
| `Showcases/Color/BlackbodySweep` | A blackbody lamp swept from warm to cold in even mired steps, with a Timeline for movie mode | cp-29 | Tier 2: Planck's law |
| `Showcases/Color/SodiumBox` | A sodium lamp's two lines turning the world monochrome | cp-31 | Tier 2: line spectrum |
| `Showcases/Color/ColorChecker` | The 24 patches under nine lamps (D65 to F11 and sodium) via `LightSwitcher` | cp-32, cp-35 | Tier 2: measured spectra |
| `Showcases/Color/Metamers` | Pairs of colors that match under one lamp and split under another | cp-36 | Tier 2: spectra, same CIE sums |
| `Showcases/Color/FilterStack` | Tinted glass absorbing by Beer-Lambert | cp-48 | Tier 3: Beer-Lambert per wavelength |

### Lights and light transport

| Scene | What it shows | Checkpoint | Free or built |
|---|---|---|---|
| `Showcases/Lights/CornellBox` | The reference scene, and the one the build list opens | cp-10 on | Tier 1: bounces, color bleeding |
| `Showcases/Lights/ManyLights` | Many lamps, picked by power for next-event estimation | cp-38 | Tier 4: light sampling |
| `Showcases/Lights/SphereLamp` | A sphere lamp sampled by the cone it fills | cp-39 | Tier 4: light sampling |
| `Showcases/Lights/MirrorBox` | A mirror ball and a glass ball with a caustic, the scene for comparing strategies (Sum, Average, MIS, the strategy views and `StrategyGrid`) | cp-41, cp-58 to cp-61 | Tier 1 caustic, tier 4 MIS finds it |

### Glass and metal

| Scene | What it shows | Checkpoint | Free or built |
|---|---|---|---|
| `Showcases/Glass/Prism` | A convex prism refracting | cp-42, cp-43 | Tier 1: refraction, Fresnel |
| `Showcases/Glass/Metals` | Gold, copper and other metals from measured n and k | cp-45 | Tier 3: complex n + ik |
| `Showcases/Glass/BacklitPrism` | A backlit wedge, the first thing RGB can't render | cp-47 | Tier 3: $n(\lambda)$ |
| `Showcases/Glass/GlassDragon` | The Stanford dragon (202,520 triangles) in SF11 glass on a glossy black floor (a 25% mirror) in the photographed Studio Small 09 (HDRI turned 90 degrees). It is the first triangle mesh (look-dev 2026-12-09). The inactive `Movie Mode` object films `DragonTurn.playable`, the dragon turning once in 12 s. Strategy MIS, exposure +1, thousands of samples for the final | cp-82 | Tier 3 colors, tier 4 mesh, BVH |
| `Showcases/Glass/DiamondSahur` | "Tung Tung Tung Sahur" (Eks.Art, CC BY 4.0) three times on the dragon's floor and studio: gold (measured n and k), diamond (n_d 2.4175, V_d 55.3) and the model's own texture on a matte surface. The camera tilts down so the horizon leaves the frame. Strategy MIS, exposure 0 | look-dev | Tier 3: complex n + ik (gold), $n(\lambda)$ (diamond) |
| `Showcases/Glass/PrismScreen` | A slit lamp's rainbow found by path tracing alone, the noisy cliffhanger before light tracing | cp-50 | Tier 4: light tracing makes it visible |

### Fog

| Scene | What it shows | Checkpoint | Free or built |
|---|---|---|---|
| `Showcases/Fog/FogCornell` | The Cornell box filled with scattering haze | cp-63 | Tier 4: fog volume |
| `Showcases/Fog/PrismFog` | PrismBeam in haze, seen from the side | cp-63 | Tier 3: $n(\lambda)$, tier 4: fog |
| `Showcases/Fog/RayleighTank` | A white beam through 2 m of Rayleigh haze ($p = 4$). The haze glows blue where the beam enters and the spot on the screen is orange, like a sunset in a tank. Strategy MIS, Gamut Mapping on | cp-64 | Tier 3: $\sigma(\lambda)$, tier 4: fog |
| `Showcases/Fog/BallLensFog` | A flint glass ball focusing a white beam in haze, seen from above. The edges are orange-red before the focus and blue after it, with the colors swapping at the focus (chromatic aberration). RGB focuses every color at one point. Strategy MIS, Max Bounces 8, Gamut Mapping on, exposure +1 | cp-66 | Tier 3: $n(\lambda)$, tier 4: fog |
| `Showcases/Fog/MilkyTank` | A white beam through a water tank with a little milk in it (fog placed inside glass). The milk glows bluish from the side and the spot on the screen is orange, the Tyndall effect. The image is grainy, since only joins inside the tank light the milk. Strategy MIS, Max Bounces 8, Gamut Mapping on, 4096 samples | cp-67 | Tier 3: $\sigma(\lambda)$, tier 4: fog |

### Waves

| Scene | What it shows | Checkpoint | Free or built |
|---|---|---|---|
| `Showcases/Waves/SoapBubble` | A soap bubble floating in a real photographed studio (the Studio Small 09 HDRI turned 90 degrees, look-dev 2026-12-09), its film reflecting the softboxes with interference colors, thinnest at the top where it drains. Raise the `SoapFilm` material's Drainage to 3000 nm and the spectral film turns white below while RGB keeps fake rainbow stripes. Max Bounces 16, exposure +1, Gamut Mapping on | cp-72 | Tier 4: thin-film BSDF |
| `Showcases/Waves/CompactDisc` | A CD (circular grooves 1.6 $\mu$m apart) on the wooden tabletop under the photographed studio (look-dev 2026-12-09). Every softbox throws a broad rainbow sector and the small lamps throw streaks through the center, while RGB shows separate red, green and blue dots instead. Strategy MIS, Max Bounces 8, exposure +1, Gamut Mapping on The inactive `Movie Mode` object films `CDOrbit.playable`, the camera swinging 60 degrees around the disc and back in 10 s on a `Camera Orbit` pivot. Turn off the camera's `FlyCamera` before filming, because it resets the camera's rotation every frame and cancels the pivot's turn. | cp-74 | Tier 4: grating BSDF |

### Classics

Homages to famous rendering images (look-dev 2026-12-09). The meshes come from `Tools/Spectral Path Tracer/Meshes`, which rebuilds them from 2D profiles.

| Scene | What it shows | Checkpoint | Free or built |
|---|---|---|---|
| `Showcases/Classics/JensenCausticBox` | Jensen's photon mapping image. A mirror ball and an SF11 glass ball in the Cornell box under a small ceiling light, with the glass ball focusing a caustic onto the floor. Strategy MIS, Max Bounces 16, exposure +2 | look-dev | Tier 1 caustic, tier 4 MIS finds it |
| `Showcases/Classics/VeachEgg` | Veach's glass egg. A small warm lamp sealed inside a glass egg (two nested shells) is the only light in the Cornell box. Every path to the lamp crosses glass, so path tracing alone is very noisy, while MIS with light tracing is clean at the same sample count (Strategy Path Tracing against MIS) | look-dev | Tier 4: light tracing and MIS |
| `Showcases/Classics/GlassOfWater` | A tumbler of water on a white card on the wooden table, with a ColorChecker behind it, a warm sun from behind the left and the studio photo at half strength. The water flips and stretches the checker, and the glass throws a bright caustic into its own shadow. Strategy MIS, Max Bounces 12, exposure 0 | look-dev | Tier 1: refraction, caustic. Tier 3: water's $n(\lambda)$ |

## Furnaces

Scenes with an answer known from the math. `Tools/README.md` gives each one's expected result and how to check it.

| Scene | Checks | Checkpoint | Free or built |
|---|---|---|---|
| `Furnaces/Furnace`, `FurnacePlanes` | A white furnace: a lossless object in a uniform sky reads 1 | cp-23 | Tier 4: debugging check, no effect |
| `Furnaces/FurnaceMirror`, `FurnaceGlass`, `FurnaceDispersive` | The same for mirrors, glass and dispersive glass | cp-41, cp-43, cp-46 | Tier 4: check, tier 3 glass |
| `Furnaces/LightFurnace` | Light paths' throughput at every depth | cp-52 | Tier 4: light tracing check |
| `Furnaces/BeamFloor` | A collimated beam on a floor, $\frac{0.5}{\pi}\cos 30^\circ$ | cp-54 | Tier 4: beam check |
| `Furnaces/FogBeamFloor` | The same through an absorbing fog slab, Beer-Lambert in closed form | cp-62 | Tier 4: fog volume check |
| `Furnaces/FogFurnace` | Scattering-only fog in a white sky still reads 1 | cp-63 | Tier 4: fog volume check |
