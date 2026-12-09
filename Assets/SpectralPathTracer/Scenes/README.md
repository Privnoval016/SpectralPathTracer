# Scenes

Every scene, grouped by what it's for. Open a scene, set the settings listed for it on the `PathTracerSettings` asset, and
let it accumulate. Each scene's checkpoint devlog in `Docs/Checkpoints/` has the full story.

## Demos

The presentation's shots. Each one is a comparison: RGB against spectral, in split screen unless noted.

| Scene | What it shows | Settings | Checkpoint |
|---|---|---|---|
| `Demos/PrismBeam` | Proposal demo #1. A white beam split into a rainbow on a screen. RGB shows one white line. | Strategy Sum or MIS, Gamut Mapping on, Split Axis Horizontal | cp-56, cp-57a |
| `Demos/DiamondVsGlass` | Proposal demo #2. A round brilliant diamond above the same cut in crown glass: brilliance and fire against a dull stone. `GemTurntable` spins them for movie mode. | Max Bounces 64, Gamut Mapping on, exposure +1, Split Axis Vertical | cp-70, cp-57a |
| `Demos/TwoPrisms` | Newton's recombination. A second, reversed prism turns the rainbow back into white. | Strategy Sum or MIS, Gamut Mapping on, Split Axis Horizontal | cp-57 |
| `Demos/PrismOnBlack` | The classic prism on black: a flint prism at minimum deviation, the white beam and the spectrum glowing in a thin haze. RGB shows one white beam. Full frames side by side, since the spectrum runs diagonally. | Strategy MIS, Max Bounces 8, Gamut Mapping on, exposure +3 | cp-63a |

## Showcases

One feature each, in the order the renderer gained them.

### Color

| Scene | What it shows | Checkpoint |
|---|---|---|
| `Showcases/Color/CornellBoxMeasured` | The Cornell box with its measured spectra instead of RGB colors | cp-28 |
| `Showcases/Color/BlackbodySweep` | A blackbody lamp swept from warm to cold in even mired steps, with a Timeline for movie mode | cp-29 |
| `Showcases/Color/SodiumBox` | A sodium lamp's two lines turning the world monochrome | cp-31 |
| `Showcases/Color/ColorChecker` | The 24 patches under nine lamps (D65 to F11 and sodium) via `LightSwitcher` | cp-32, cp-35 |
| `Showcases/Color/Metamers` | Pairs of colors that match under one lamp and split under another | cp-36 |
| `Showcases/Color/FilterStack` | Tinted glass absorbing by Beer-Lambert | cp-48 |

### Lights and light transport

| Scene | What it shows | Checkpoint |
|---|---|---|
| `Showcases/Lights/CornellBox` | The reference scene, and the one the build list opens | cp-10 on |
| `Showcases/Lights/ManyLights` | Many lamps, picked by power for next-event estimation | cp-38 |
| `Showcases/Lights/SphereLamp` | A sphere lamp sampled by the cone it fills | cp-39 |
| `Showcases/Lights/MirrorBox` | A mirror ball and a glass ball with a caustic, the scene for comparing strategies (Sum, Average, MIS, the strategy views and `StrategyGrid`) | cp-41, cp-58 to cp-61 |

### Glass and metal

| Scene | What it shows | Checkpoint |
|---|---|---|
| `Showcases/Glass/Prism` | A convex prism refracting | cp-42, cp-43 |
| `Showcases/Glass/Metals` | Gold, copper and other metals from measured n and k | cp-45 |
| `Showcases/Glass/BacklitPrism` | A backlit wedge, the first thing RGB can't render | cp-47 |
| `Showcases/Glass/GlassDragon` | The Stanford dragon (202,520 triangles) in SF11 glass on a white floor under the studio lamps, the first triangle mesh. Render it with Strategy MIS so its caustics reach the floor | cp-82 |
| `Showcases/Glass/PrismScreen` | A slit lamp's rainbow found by path tracing alone, the noisy cliffhanger before light tracing | cp-50 |

### Fog

| Scene | What it shows | Checkpoint |
|---|---|---|
| `Showcases/Fog/FogCornell` | The Cornell box filled with scattering haze | cp-63 |
| `Showcases/Fog/PrismFog` | PrismBeam in haze, seen from the side | cp-63 |
| `Showcases/Fog/RayleighTank` | A white beam through 2 m of Rayleigh haze ($p = 4$): the haze glows blue where the beam enters and the spot on the screen is orange, a sunset in a tank. Strategy MIS, Gamut Mapping on | cp-64 |
| `Showcases/Fog/BallLensFog` | A flint glass ball focusing a white beam in haze, seen from above: orange-red edges before the focus, blue after, the colors swapping at the focus (chromatic aberration). RGB focuses every color at one point. Strategy MIS, Max Bounces 8, Gamut Mapping on, exposure +1 | cp-66 |
| `Showcases/Fog/MilkyTank` | A white beam through a water tank with a little milk in it (fog placed inside glass): the milk glows bluish from the side and the spot on the screen is orange, the Tyndall effect. Grainy, since only joins inside the tank light the milk. Strategy MIS, Max Bounces 8, Gamut Mapping on, 4096 samples | cp-67 |

## Furnaces

Scenes with an answer known from the math. `Tools/README.md` has each one's expected result and how to check it.

| Scene | Checks | Checkpoint |
|---|---|---|
| `Furnaces/Furnace`, `FurnacePlanes` | A white furnace: a lossless object in a uniform sky reads 1 | cp-23 |
| `Furnaces/FurnaceMirror`, `FurnaceGlass`, `FurnaceDispersive` | The same for mirrors, glass and dispersive glass | cp-41, cp-43, cp-46 |
| `Furnaces/LightFurnace` | Light paths' throughput at every depth | cp-52 |
| `Furnaces/BeamFloor` | A collimated beam on a floor, $\frac{0.5}{\pi}\cos 30^\circ$ | cp-54 |
| `Furnaces/FogBeamFloor` | The same through an absorbing fog slab, Beer-Lambert in closed form | cp-62 |
| `Furnaces/FogFurnace` | Scattering-only fog in a white sky still reads 1 | cp-63 |
