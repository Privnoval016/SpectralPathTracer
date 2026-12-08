/**
 * <summary>
 * Ends dim paths at random and boosts the survivors so the average stays exact.
 * </summary>
 */

#ifndef SPT_RUSSIAN_ROULETTE_INCLUDED
#define SPT_RUSSIAN_ROULETTE_INCLUDED

#include "../Spectrum/SampledSpectrum.hlsl"

/**
 * <summary>
 * Plays Russian roulette, surviving with probability equal to the largest lane.
 * </summary>
 * <param name="throughput">The path's throughput, boosted in place when the roll is played.</param>
 * <param name="u">A uniform random number in [0, 1).</param>
 * <returns>True if the path survives.</returns>
 */
bool SurvivesRoulette(inout SampledSpectrum throughput, float u)
{
    bool survives = true;
    float largestLane = MaxValue(throughput);

    // paths at full strength or brighter always continue
    if (largestLane < 1.0f)
    {
        survives = u < largestLane;
        throughput /= largestLane; // throughput scaling to be unbiased
    }

    return survives;
}

/**
 * <summary>
 * Plays Russian roulette on the fraction of a light path's starting throughput it still carries.
 * </summary>
 * <param name="throughput">The path's throughput, boosted in place when the roll is played.</param>
 * <param name="start">The throughput the path left its lamp with.</param>
 * <param name="u">A uniform random number in [0, 1).</param>
 * <returns>True if the path survives.</returns>
 */
bool SurvivesRouletteFrom(inout SampledSpectrum throughput, SampledSpectrum start, float u)
{
    // a lamp's power would otherwise decide how often its paths die
    float scale = MaxValue(start);
    SampledSpectrum relative = throughput / scale;
    bool survives = SurvivesRoulette(relative, u);

    throughput = relative * scale;
    return survives;
}

#endif
