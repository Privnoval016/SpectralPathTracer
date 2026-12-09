/**
 * <summary>
 * The per-lane values a path carries which are four wavelengths in spectral mode or (r, g, b, 0) in RGB mode.
 * </summary>
 */

#ifndef SPT_SAMPLED_SPECTRUM_INCLUDED
#define SPT_SAMPLED_SPECTRUM_INCLUDED

#include "SampledWavelengths.hlsl"
#include "../GpuData.hlsl"
#include "Cie.hlsl"

#ifdef SPECTRAL // render in spectral mode

#define ACTIVE_LANES 4
#define ALL_LANES (PATHFLAGS_LANE0 | PATHFLAGS_LANE1 | PATHFLAGS_LANE2 | PATHFLAGS_LANE3) // the hero wavelength and three rotations of it

#else // render in RGB mode

#define ACTIVE_LANES 3
#define ALL_LANES (PATHFLAGS_LANE0 | PATHFLAGS_LANE1 | PATHFLAGS_LANE2)

#endif

typedef float4 SampledSpectrum; // typedef to preserve float4s built in operators

/**
 * <summary>
 * Converts a sampled spectrum to the color the accumulation buffer holds which is XYZ in spectral mode and linear sRGB in RGB mode.
 * </summary>
 * <param name="spectrum">The sampled spectrum.</param>
 * <param name="wavelengths">The sampled wavelengths.</param>
 * <returns>The color to accumulate.</returns>
 */
float3 SpectrumToColor(SampledSpectrum spectrum, SampledWavelengths wavelengths)
{
#ifdef SPECTRAL
    // each lane estimates XYZ as L cmf / p, and their average over the y-bar integral is the sample's XYZ
    float3 xyz = 0.0f;
    for (uint lane = 0u; lane < 4u; lane++)
        xyz += spectrum[lane] * MatchingFunctions(wavelengths.Lambda[lane]) / wavelengths.Pdf[lane];

    float3 color = xyz / (ACTIVE_LANES * CIE_Y_INTEGRAL);
#else
    float3 color = spectrum.rgb;
#endif


    return color;
}


/**
 * <summary>
 * The lanes a new path starts with.
 * </summary>
 * <returns>The lane flags.</returns>
 */
uint StartingLanes()
{
#ifdef SPECTRAL
    // a locked wavelength is a single wavelength so only the hero lane carries it
    return _LockedWavelength > 0.0f ? PATHFLAGS_LANE0 : ALL_LANES;
#else
    return ALL_LANES;
#endif
}

/**
 * <summary>
 * Creates a lane mask from the path flags.
 * </summary>
 * <param name="flags">The path flags.</param>
 * <returns>The lane mask.</returns>
 */
SampledSpectrum LaneMask(uint flags)
{
    return float4(
        (flags & PATHFLAGS_LANE0) != 0u,
        (flags & PATHFLAGS_LANE1) != 0u,
        (flags & PATHFLAGS_LANE2) != 0u,
        (flags & PATHFLAGS_LANE3) != 0u);
}

/**
 * <summary>
 * Finds the largest of the lanes.
 * </summary>
 * <param name="spectrum">The sampled spectrum.</param>
 * <returns>The largest lane.</returns>
 */
float MaxValue(SampledSpectrum spectrum)
{
    return max(max(spectrum.x, spectrum.y), max(spectrum.z, spectrum.w));
}

/**
 * <summary>
 * Computes the average value of the lanes.
 * </summary>
 * <param name="spectrum">The sampled spectrum.</param>
 * <returns>The average value of the lanes.</returns>
 */
float AverageValue(SampledSpectrum spectrum)
{
    return dot(spectrum, 1.0f) / ACTIVE_LANES;
}

/**
 * <summary>
 * The color a sample adds to the sums, from its lanes and the lanes still alive.
 * </summary>
 * <param name="radiance">The sample's light per lane.</param>
 * <param name="flags">The path's flags, whose lane bits say which lanes are alive.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>XYZ in spectral mode and linear sRGB in RGB mode.</returns>
 */
float3 SampleColor(SampledSpectrum radiance, uint flags, SampledWavelengths wavelengths)
{
    // lanes that ended early count as zero so the survivors are scaled up to stand in for them
    float3 color = SpectrumToColor(radiance / AverageValue(LaneMask(flags)), wavelengths);

#ifdef SPECTRAL
    // a locked wavelength is no integral to estimate so the sample is the radiance at that wavelength
    if (_LockedWavelength > 0.0f)
        color = radiance.xxx;
#endif


    return color;
}

/**
 * <summary>
 * Picks one of a path's lanes evenly.
 * </summary>
 * <param name="lanes">The PathFlags lane bits still carrying light.</param>
 * <param name="u">A uniform random number in the range [0, 1).</param>
 * <returns>The lane's index, 0 to 3.</returns>
 */
uint PickLane(uint lanes, float u)
{
    uint target = min((uint)(u * countbits(lanes)), countbits(lanes) - 1u);
    uint lane = 0u;
    uint seen = 0u;
    for (uint k = 0u; k < 4u; k++)
    {
        bool active = (lanes & (PATHFLAGS_LANE0 << k)) != 0u;
        if (active && seen == target)
            lane = k;
        seen += active ? 1u : 0u;
    }


    return lane;
}

#endif
