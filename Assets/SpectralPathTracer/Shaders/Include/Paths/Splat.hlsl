/**
 * <summary>
 * Adding light to any pixel from many threads at once.
 * </summary>
 */

#ifndef SPT_SPLAT_INCLUDED
#define SPT_SPLAT_INCLUDED

static const float SPLAT_SCALE = 1024.0f; // integer steps per unit of radiance
static const float SPLAT_LIMIT = 16777216.0f; // 2^24 steps so a frame's sums can't wrap

/**
 * <summary>
 * Adds light to any pixel from any thread.
 * </summary>
 * <param name="splats">The splat buffer.</param>
 * <param name="pixelIndex">The pixel the light lands on.</param>
 * <param name="color">The light to add.</param>
 * <param name="u">A uniform random number for the rounding.</param>
 */
void Splat(RWByteAddressBuffer splats, uint pixelIndex, float3 color, float u)
{
    // rounds up with probability frac(x) so the steps average to x
    uint3 steps = (uint3)floor(min(color * SPLAT_SCALE, SPLAT_LIMIT) + u);

    uint address = pixelIndex * 12u; // three uints of 4 bytes per pixel
    splats.InterlockedAdd(address, steps.x);
    splats.InterlockedAdd(address + 4u, steps.y);
    splats.InterlockedAdd(address + 8u, steps.z);
}

#endif
