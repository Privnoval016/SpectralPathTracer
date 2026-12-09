# cp-57a-split-screen-demos

Goal. Every demo is a split-screen comparison: RGB against spectral, the same path tracer and the same random numbers,
differing only in how color is carried. The finished demos were reframed so a centered divider runs through the effect, and
split screen gained a horizontal divider for effects that run vertically on screen.

This came after a misstep worth recording. Asked for "comparisons with the regular non path renderer", the first proposal was a URP
raster twin. The learner meant our own RGB mode: "all the demos should be able to use the splitscreen mode thats the whole
point". The URP idea was dropped entirely.

## What changed

1. **`SplitAxis` setting** (Vertical or Horizontal), shown with split screen.
   - It travels in the existing `_SplitScreen` constant: 0 off, 1 vertical, 2 horizontal.
   - Display picks rows or columns, and draws the divider line on the matching axis.
   - `SplitDivider` drags along the axis.
   - Vertical split and every non-split image are byte-identical.
2. **PrismBeam** for a horizontal split: the camera turned 12.6 degrees and pitched up 5.7 so the stripe sits mid-frame, and
   the sky raised to 5% so the room reads. Spectral above the divider shows the whole rainbow, and RGB below shows its single
   white line at the same spot.
3. **DiamondVsGlass** stacked, diamond behind (above in the image) and glass in front, both centered. A vertical divider makes a
   $2\times 2$: RGB and spectral, diamond and glass. A `GemTurntable` timeline spins both gems once in 12 s, with a Movie Mode object
   (disabled) for filming.
4. **TwoPrisms** for a horizontal split: aimed between the prism pair and the screen, nudged 2.6 degrees up so the divider
   crosses the stripe, sky 5%.

## Free or built?
- **The split-screen demos** are tier 4. They add no effect. They show what spectral color carrying adds, since both halves use the same path tracer and random numbers.

## Decisions

- **The comparison is always split screen.** It isolates exactly what the spectral pipeline adds. A different renderer would
  compare everything at once.
- **A horizontal divider, not a different layout.** A prism's white line and its rainbow share the same strip of screen, so any
  vertical divider hides part of one of them. Across the stripe, each half shows the whole of its own version.
- **Axis in `_SplitScreen`**, with no new constant, so no header regeneration and no change to the frame constant layout.
- **Per-demo settings:** PrismBeam and TwoPrisms use Split Axis Horizontal, and DiamondVsGlass uses Vertical, all with the
  divider at 0.5.

## Verification

| Check | Result |
|---|---|
| Compile, 13 kernel files | no messages |
| Cornell spectral and RGB, ColorChecker | byte-identical to cp-51 |
| Split stills, 1080p, 512 samples, in `Recordings/Stills/` | `prism-split` (horizontal), `gems-split` (vertical $2\times 2$), `twoprisms-split` (horizontal) |

## Shots to capture

- [ ] Each demo with the divider dragged slowly across the effect.
- [ ] The gem turntable in movie mode, split vertically.
