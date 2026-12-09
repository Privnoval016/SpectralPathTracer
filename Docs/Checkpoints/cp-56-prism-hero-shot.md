# cp-56-prism-hero-shot

Goal. Proposal demo #1: white light split into a rainbow by a prism, rendered spectrally, beside the same scene in RGB that
can't split it. cp-50 left this as a cliffhanger, a rainbow that path tracing found only as speckle after 8,192 samples.
With a collimated beam (cp-54), light tracing (cp-53) and gamut mapping (cp-55), it renders clean in 256 samples.

Scene `PrismBeam.unity`, built from cp-50's `PrismScreen`:
- a 3 mm by 7.2 cm D65 white beam (irradiance 50) in place of the slit lamp, aimed through the N-SF11 prism's center;
- the screen widened to 0.6 m so the whole spectrum lands on it;
- the 2% gray sky kept;
- a camera that sees the prism in the foreground and the screen behind it.

No renderer code changed.

**To film it:** turn on Light Paths and Gamut Mapping (Tone Mapping None, the look chosen in cp-55). Split screen or an RGB render
gives the comparison.

## The math

### Path tracing plus light tracing, with nothing counted twice

Adding the two estimators double counts only light both can find. In this scene each piece of light has exactly one:

- **The beam's light, wherever it goes after the glass** (the rainbow, its faint bounce light, the reflections off the
  prism's faces) comes only from light paths. NEE can't reach a beam through delta glass, and no bounce hits a delta beam.
- **The 2% sky** comes only from camera paths, since light paths start only at lamps in the light table.

So with Light Paths on, the sum is exact without MIS. The one condition is that the whole beam enters the prism. A beam edge
hitting a wall directly would be found by NEE and by light tracing both. The beam is 60% of the prism's height for that
reason. A path-traced-only render confirms it: no trace of the rainbow.

### Why RGB shows a white line

RGB glass refracts by one index, $n_d$, and all three channels travel one path. They bend together and land together, a white
line where green would be. Spectral light paths carry wavelengths: each refracts by its own Sellmeier index, and past the first
dispersive face only the hero wavelength continues (cp-46), so the colors fan out. SF11's index rises steeply toward blue, which
is why the spectrum is compact from red to green and long from blue to violet.

### The two thin lines

Left of the rainbow, a sharp white line and a faint one: the beam reflected off the prism's faces by Fresnel's equations. They
don't disperse, so they're the same in RGB. cp-50 saw the same ghost as a speckled stripe, and real prisms show it.

## Free or built?
- **The prism's colors** are tier 3. SF11's $n(\lambda)$ fans the wavelengths apart, and no renderer code changed in this checkpoint.
- **Seeing the rainbow on the screen** is tier 4. It needs the beam (cp-54), light tracing (cp-53) and gamut mapping (cp-55). Path tracing alone left only speckle.
- **The single white line in RGB** comes from a missing model. RGB glass has one index, so the channels bend together.
- **The two thin white lines beside the rainbow** are tier 1. They are Fresnel reflections off the prism's faces.

## Decisions

**[Learn] Is path tracing plus light tracing double counted here?** No: each light is found by exactly one estimator. The answer
given was that only the screen doubles. It's the reverse: the screen's rainbow is the one thing camera paths can't find at
all. Everything doubling was the Cornell box, whose diffuse lamp both estimators reach. The prism gets no light-traced light,
since glass can't connect to the camera.

**[Learn] What does the RGB half's screen show?** A white line. The answer given was the same rainbow, less saturated. But RGB
channels share one path, so they can't separate. Three colored stripes would need one index per channel, which cp-46
rejected as fake, and light tracing works the same in RGB mode.

**[Decide] Which beam?** A thin white sheet, 3 mm wide (recommended). It gives the sharp bands of Newton's experiment. A 2 cm
beam blurs neighboring colors toward white, and a sodium beam fits better as a second shot.

**[Decide] How is the room lit?** The 2% sky with Light Paths on (recommended). It's exact here, by the first question. Pure
light tracing leaves the prism black, and a ceiling lamp would double count until MIS.

**Decisions made without asking, recorded for the video:**

- **Beam strength 50**, so the rainbow sits near the top of the display's range with gamut mapping on and no tone curve.
- **Beam height 60% of the prism's 12 cm length**, so all of the beam enters the glass and nothing double counts.
- **The screen widened from 0.3 to 0.6 m**, after the first render ran the violet end off the screen's edge.
- **The camera, after two failed tries.** The first view looked across the slit wall with the screen in a corner, and the
  second stepped back behind the slit wall and showed black. The camera now sits at $(0.25, 0.5, 0.35)$ on the screen's
  lit side, where prism and screen are 35 degrees apart in view.
- **The slit walls stay** as a dark backdrop. The beam starts just in front of them, so they never block it.
- **The Windows check is still deferred.** cp-56 is a DX12 checkpoint, and no Windows machine has been at hand since cp-18.

## Verification

| Check | Result |
|---|---|
| Spectral, Light Paths on, gamut mapping, 256 samples (22 s) | a clean rainbow across the screen, red to violet, with the prism and room dimly lit by the sky |
| cp-50's slit lamp, path traced, for comparison | speckle after 8,192 samples (13 minutes) |
| The same view path traced only | no rainbow, only sky-lit surfaces, so nothing is counted twice |
| RGB, same settings | one white line where the rainbow is |
| Renderer code | unchanged |

## Shots to capture

- [ ] The hero shot: the rainbow on the screen behind the prism, 256 samples.
- [ ] RGB beside spectral: the white line against the rainbow.
- [ ] cp-50's speckled rainbow (13 minutes) cut against this one (22 seconds).

## Explainers to build (Manim)

- Light from the beam fanning through the prism onto the screen, colors ordered by index.
- Camera paths bouncing off the screen, unable to find the beam through the glass, and light paths finding it directly.
