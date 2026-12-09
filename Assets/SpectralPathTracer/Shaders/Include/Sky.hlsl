/**
 * <summary>
 * The sky's radiance in a direction, seen by camera rays and used as a light by bounces.
 * </summary>
 */

#ifndef SPT_SKY_INCLUDED
#define SPT_SKY_INCLUDED

#include "Common.hlsl"
#include "GpuData.hlsl"
#include "Spectrum/SigmoidSpectrum.hlsl"
#include "Spectrum/RgbSpectrum.hlsl"
#include "Spectrum/MaterialSpectra.hlsl"

Texture2D<float4> _EnvironmentColors; // the sky photo's linear rgb per texel
Texture2D<float4> _EnvironmentCoefficients; // each texel's sigmoid fit with its brightness in w

/**
 * <summary>
 * Where a direction lands on the equirectangular sky photo.
 * </summary>
 * <param name="direction">The direction to look in.</param>
 * <returns>The photo's u and v, v = 1 straight up.</returns>
 */
float2 EnvironmentUv(float3 direction)
{
    // u grows as you turn right from +z so the photo isn't mirrored
    float u = (atan2(direction.x, direction.z) + _EnvironmentRotation) / (2.0f * PI) + 0.5f;
    float v = asin(clamp(direction.y, -1.0f, 1.0f)) / PI + 0.5f;


    return float2(frac(u), v);
}

/**
 * <summary>
 * The sky photo's spectrum in a direction, blending the four texels around it.
 * </summary>
 * <param name="direction">The direction to look in.</param>
 * <param name="lambda">One wavelength per lane, in nm.</param>
 * <returns>The photo's spectral shape and brightness per lane, before D65.</returns>
 */
SampledSpectrum EnvironmentShape(float3 direction, float4 lambda)
{
    uint width;
    uint height;
    _EnvironmentCoefficients.GetDimensions(width, height);

    // same trick as the albedo textures, every texel becomes a spectrum before blending
    float2 texel = EnvironmentUv(direction) * float2(width, height) - 0.5f;
    int2 corner = (int2)floor(texel);
    float2 blend = texel - corner;

    SampledSpectrum shape = 0.0f;
    for (uint i = 0u; i < 4u; i++)
    {
        int2 offset = int2(i & 1u, i >> 1u);
        int2 wrapped = int2((uint)(corner.x + offset.x + (int)width) % width, clamp(corner.y + offset.y, 0, (int)height - 1)); // wraps around, clamps at the poles
        float weight = (offset.x == 1 ? blend.x : 1.0f - blend.x) * (offset.y == 1 ? blend.y : 1.0f - blend.y);

        float3 color = _EnvironmentColors.Load(int3(wrapped, 0)).rgb;
        shape += weight * UpsampledSpectrum(color, _EnvironmentCoefficients.Load(int3(wrapped, 0)), lambda);
    }


    return shape;
}

float3 SkyRadiance(float3 direction)
{
    float3 radiance;
    if (direction.y < 0.0f)
    {
        // below the horizon it's just the ground color
        radiance = _SkyGroundColor.rgb;
    }
    else
    {
        // above the horizon, blend horizon to zenith by the angle from the zenith
        float elevation = asin(saturate(direction.y)) / (PI / 2.0f); // squish elevation into [0, 1]
        radiance = lerp(_SkyHorizonColor.rgb, _SkyZenithColor.rgb, elevation);
    }

    // a photo sky replaces the three colors
    if (_EnvironmentStrength > 0.0f)
        radiance = _EnvironmentStrength * _EnvironmentColors.SampleLevel(linear_repeat_sampler, EnvironmentUv(direction), 0.0f).rgb;


    return radiance;
}

/**
 * <summary>
 * The sky's radiance in a direction at the path's wavelengths.
 * </summary>
 * <param name="direction">The direction to look in.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>The sky's radiance per lane.</returns>
 */
SampledSpectrum SkySpectrum(float3 direction, SampledWavelengths wavelengths)
{
#ifdef SPECTRAL
    // the same blend as SkyRadiance, done on the spectra which converts to the same blend of colors
    float4 shape = direction.y < 0.0f
        ? UpsampledSpectrum(_SkyGroundColor.rgb, _SkyGroundSpectrum, wavelengths.Lambda)
        : lerp(UpsampledSpectrum(_SkyHorizonColor.rgb, _SkyHorizonSpectrum, wavelengths.Lambda), UpsampledSpectrum(_SkyZenithColor.rgb, _SkyZenithSpectrum, wavelengths.Lambda),
               asin(saturate(direction.y)) / (PI / 2.0f));
    if (_EnvironmentStrength > 0.0f)
        shape = _EnvironmentStrength * EnvironmentShape(direction, wavelengths.Lambda);
    SampledSpectrum radiance = shape * D65Spectrum(wavelengths.Lambda); // the sky is a light so its white is D65
#else
    SampledSpectrum radiance = float4(SkyRadiance(direction), 0.0f);
#endif

    return radiance;
}

#endif