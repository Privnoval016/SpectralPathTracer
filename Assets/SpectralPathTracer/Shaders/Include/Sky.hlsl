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
StructuredBuffer<float> _EnvironmentRows; // each row's cdf over its texels, width + 1 values a row
StructuredBuffer<float> _EnvironmentColumn; // the cdf over rows, height + 1 values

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
 * Where on a stretch of a cdf a uniform number lands.
 * </summary>
 * <param name="cdf">The buffer holding the cdf.</param>
 * <param name="start">Where the stretch starts.</param>
 * <param name="count">How many values it has, one more than its intervals.</param>
 * <param name="u">A uniform random number in the range [0, 1).</param>
 * <returns>The interval u falls in, from 0 to count - 2.</returns>
 */
uint FindInterval(StructuredBuffer<float> cdf, uint start, uint count, float u)
{
    // binary search for the last value at or below u
    uint low = 0u;
    uint high = count - 1u;
    while (low + 1u < high)
    {
        uint middle = (low + high) / 2u;
        if (cdf[start + middle] <= u)
            low = middle;
        else
            high = middle;
    }


    return low;
}

/**
 * <summary>
 * The direction a point on the sky photo looks along, the inverse of EnvironmentUv.
 * </summary>
 * <param name="uv">The point on the photo.</param>
 * <returns>The unit direction.</returns>
 */
float3 EnvironmentDirection(float2 uv)
{
    float latitude = (uv.y - 0.5f) * PI;
    float longitude = (uv.x - 0.5f) * 2.0f * PI - _EnvironmentRotation;


    return float3(sin(longitude) * cos(latitude), sin(latitude), cos(longitude) * cos(latitude));
}

/**
 * <summary>
 * The pdf per steradian of picking a direction on the sky photo, from the same tables that pick it.
 * </summary>
 * <param name="texel">The texel the direction lands in.</param>
 * <param name="size">The photo's width and height.</param>
 * <param name="cosLatitude">The cosine of the direction's angle above the horizon.</param>
 * <returns>The pdf per steradian.</returns>
 */
float EnvironmentTexelPdf(uint2 texel, uint2 size, float cosLatitude)
{
    float row = _EnvironmentColumn[texel.y + 1u] - _EnvironmentColumn[texel.y];
    uint start = texel.y * (size.x + 1u);
    float column = _EnvironmentRows[start + texel.x + 1u] - _EnvironmentRows[start + texel.x];
    float pdfUv = row * column * size.x * size.y; // uniform inside the texel, so per unit of u and v

    // the photo squeezes a whole row into a ring that shrinks toward the poles
    return cosLatitude > 0.0f ? pdfUv / (2.0f * PI * PI * cosLatitude) : 0.0f;
}

/**
 * <summary>
 * Picks a direction toward the sky photo, brighter parts more often.
 * </summary>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <param name="pdf">The pdf per steradian of the direction picked.</param>
 * <returns>The unit direction.</returns>
 */
float3 SampleEnvironment(float2 u, out float pdf)
{
    uint2 size;
    _EnvironmentColors.GetDimensions(size.x, size.y);

    // pick a row by its share of the light, then a texel in it
    uint y = FindInterval(_EnvironmentColumn, 0u, size.y + 1u, u.y);
    float rowStart = _EnvironmentColumn[y];
    float v = (y + saturate((u.y - rowStart) / max(_EnvironmentColumn[y + 1u] - rowStart, 1e-20f))) / size.y;

    uint start = y * (size.x + 1u);
    uint x = FindInterval(_EnvironmentRows, start, size.x + 1u, u.x);
    float columnStart = _EnvironmentRows[start + x];
    float uCoord = (x + saturate((u.x - columnStart) / max(_EnvironmentRows[start + x + 1u] - columnStart, 1e-20f))) / size.x;

    float3 direction = EnvironmentDirection(float2(uCoord, v));
    pdf = EnvironmentTexelPdf(uint2(x, y), size, cos((v - 0.5f) * PI));


    return direction;
}

/**
 * <summary>
 * The pdf per steradian that SampleEnvironment picks a direction.
 * </summary>
 * <param name="direction">The direction.</param>
 * <returns>The pdf per steradian.</returns>
 */
float EnvironmentPdf(float3 direction)
{
    uint2 size;
    _EnvironmentColors.GetDimensions(size.x, size.y);
    float2 uv = EnvironmentUv(direction);
    uint2 texel = min((uint2)(uv * size), size - 1u);


    return EnvironmentTexelPdf(texel, size, sqrt(saturate(1.0f - direction.y * direction.y)));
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