# cp-77-light-source-showcase

Goal. Proposal demo #3: the same room under incandescent, sodium and laser light, among others. Spectral and RGB disagree
most where the light is a few narrow lines. cp-35 built the lamps and the `LightSwitcher` but only showed them on the
ColorChecker. This checkpoint gives them a still life of real objects. It's the clearest tier 2 demo: no new physics, only
light spectra times surface spectra.

## What changed

1. **`Scenes/Demos/LightSources.unity`**, built from ColorChecker:
   - a white table and back wall;
   - the ColorChecker on the wall;
   - six CC0 models from Poly Haven: an apple, a lime, a lemon, a pomegranate, a wooden bowl and a ceramic vase;
   - the switcher's area light above and in front.
2. **A tenth lamp**, "Green laser (532 nm)", from cp-31's `Laser532` lines.
3. **`LightSources.playable` and `LampCycle.anim`**: a 15 s Timeline stepping through all ten lamps, 1.5 s each, on an
   inactive `Movie` object (PlayableDirector and MovieMode). Enable it to record. Leave it off for live switching with L.
4. **Mesh texture coordinates**:
   - `UvMapping.Mesh`, which `TracedMesh` now uses;
   - `MeshBvh` stores each vertex's u in the spare w of its position and v in the spare w of its normal;
   - `MeshUv` blends them at the hit, so downloaded models keep their texture mapping.
5. **`Materials/StillLife`**: one material per model, its photo texture as the albedo. `TextureTable` turns each texel into a
   spectrum (cp-32).
6. **`MeshBvh.BinOf` clamps** the bin index to 0 to 15. This fixes a crash on the new meshes, described below.

## Free or built?

- **Every color change between lamps** is tier 2. We wrote no code for it. The light's spectrum times each surface's spectrum
  at each wavelength does it all.
- **Mesh texture coordinates** are tier 4 machinery. They make no effect, they only let textured models in.

## The math

### Sodium

A low-pressure sodium lamp emits almost only at 589 nm. Every surface can return only what arrives, so everything in the room
sends back 589 nm light, which is one color. Surfaces differ only in how much they reflect there. The apple's red edge
reflects some, and the lime reflects less. The spectral frame is a single orange hue in different brightnesses, like a
sodium-lit street at night.

RGB multiplies the lamp's three numbers, roughly (1, 0.6, 0), by each surface's three, so a red apple stays red-orange and a
lime stays olive. That is a color difference that can't physically exist under that lamp.

### The laser

A 532 nm laser is the same with one green line, so the spectral frame is one green hue. The pomegranate and the apple reflect
little at 532 nm, so they turn dark green, while the lemon and lime stay bright.

### The control

A 2700 K bulb's spectrum is smooth, and so are most surfaces'. RGB's three-number product is close to the truth there, so the
two halves look nearly the same. Show it first, so the sodium and laser differences read as RGB's error and not a tint.

## Decisions

**[Learn] A red apple and a green leaf under sodium light look like?** Same hue, different brightness (right answer). The
learner picked "swapped colors".
- **Same hue:** the only light in the room is 589 nm, so every surface reflects only that.
- *Swapped colors* would need light of another wavelength to reach the eye, and there is none. Turning 589 nm into another
  wavelength would be fluorescence, which we don't model.
- *Orange-tinted red and green* is what RGB renders, and it's the demo's punchline.
- *Both black*: almost everything reflects some 589 nm.

**[Learn] Which lamps show the biggest RGB-spectral difference?** Sodium and the laser (right). RGB's product is only right for
smooth spectra, and narrow lines break it. A blackbody bulb is the control.

**[Decide] The scene.** A still-life room (recommended, chosen), and the learner allowed free models from the internet.
Poly Haven's CC0 models were used.

**[Decide] Switching.** Timeline plus the live key (recommended, chosen).

### Decisions made without asking

- **Poly Haven, CC0.** No license to track. Authors are credited anyway in `Meshes/README.md`. Each download was checked
  against Poly Haven's MD5 sums.
- **Six models:** a red apple, a green lime and a yellow lemon (the primaries of the demo), a deep red pomegranate, a wooden
  bowl and a white vase (a neutral that shows the light's color).
- **Mesh UVs added**, since the models are textured. u and v ride in the w of position and normal, so there's no new buffer
  and no new binding on the Metal kernels.
- **The 1k textures**, matching `TextureTable`'s 1024 by 1024 slices.
- **The laser added to the switcher** as the proposal's third promised light.
- **The pomegranate beside the bowl**, not in it. The model is bigger than the bowl.
- **Full frames for the stills, not a split.** A 50/50 split put different fruit on each side.
- **The Movie object starts inactive**, so pressing Play gives the live switcher and doesn't start recording.

## Problems hit

- **`MeshBvh` crashed on the fruit** (index out of range in `Partition`). `Bounds` stores a center and extents, so its min can
  sit a rounding step above the lowest centroid. With centroids nearly equal on one axis, that error over a tiny extent gave bin
  -1. The dragon never hit it. Fixed by clamping.
- **The first rerender still ran the old code.** The recompile hadn't taken. A forced import and recompile fixed it.
- **The Timeline didn't move the lamp.** `GetComponent<Animator>() ?? AddComponent<Animator>()` never added the Animator,
  because the Editor's missing component is a fake null that `??` doesn't see. The binding was then saved as null. A
  temporary float field on `LightSwitcher` was tried and then reverted once the real cause was found. The int `Index` animates
  fine.

## Verification

| Check | Result |
|---|---|
| Compile, console after rendered frames | clean |
| LightSources daylight, spectral, 256 samples, 960 by 540 | 24 s, the textured fruit and chart in their own colors |
| Split stills, 512 samples, 1280 by 720 | about 50 s each (daylight, incandescent, sodium, laser) |
| Timeline sampled at 0.1, 4.6, 10.6 and 13.6 s | lamps 0, 3, 7 (sodium) and 9 (laser) |

Stills in `Recordings/Stills/`: `light-sources-sodium-spectral.png`, `light-sources-sodium-rgb.png`,
`light-sources-laser-spectral.png`, `light-sources-laser-rgb.png`, `light-sources-daylight-spectral.png` and
`light-sources-incandescent-split.png`.

The baselines weren't rerun. The only change outside meshes is the BVH clamp, which can't change a tree that built without
crashing.

## Shots to capture

- [ ] The 15 s lamp cycle in split screen, the label naming each lamp.
- [ ] Bulb, then sodium, then the laser, as three slides: nearly equal, then RGB keeping colors that can't exist.
- [ ] Live: L in Play Mode during the talk.

## Explainers to build (Manim)

- A sodium line times an apple's and a lime's reflectance curves: two numbers at 589 nm, both orange.
- The same product done RGB's way, three bars times three bars, keeping red and green apart.
