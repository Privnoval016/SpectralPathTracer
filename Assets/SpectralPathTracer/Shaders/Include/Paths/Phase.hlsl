/**
 * <summary>
 * The Henyey-Greenstein phase function, how fog turns light.
 * </summary>
 */

#ifndef SPT_PHASE_INCLUDED
#define SPT_PHASE_INCLUDED

#include "../Common.hlsl"
#include "../Sampling/Sampling.hlsl"

/**
 * <summary>
 * The Henyey-Greenstein phase function, the density of turning by an angle.
 * </summary>
 * <param name="cosTheta">The cosine between the arriving and leaving directions of travel.</param>
 * <param name="g">The anisotropy, the mean cosine of the turn.</param>
 * <returns>The density per steradian and also its sampling pdf.</returns>
 */
float HenyeyGreenstein(float cosTheta, float g)
{
    float denominator = 1.0f + g * g - 2.0f * g * cosTheta;
    return (1.0f - g * g) / (4.0f * PI * denominator * sqrt(denominator));
}

/**
 * <summary>
 * Picks a direction to leave a point in fog, distributed exactly as Henyey-Greenstein.
 * </summary>
 * <param name="forward">The arriving direction of travel.</param>
 * <param name="g">The anisotropy.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <returns>The leaving direction.</returns>
 */
float3 SampleHenyeyGreenstein(float3 forward, float g, float2 u)
{
    // the turn's inverse CDF divides by g so near 0 it goes uniform
    bool even = abs(g) < 1e-3f;
    float safeG = even ? 1e-3f : g;
    float squeeze = (1.0f - safeG * safeG) / (1.0f + safeG - 2.0f * safeG * u.x);
    float cosTheta = even ? 1.0f - 2.0f * u.x : (1.0f + safeG * safeG - squeeze * squeeze) / (2.0f * safeG);
    float sinTheta = sqrt(max(0.0f, 1.0f - cosTheta * cosTheta));
    float phi = 2.0f * PI * u.y;


    return LocalToWorld(float3(sinTheta * cos(phi), sinTheta * sin(phi), cosTheta), forward);
}

#endif
