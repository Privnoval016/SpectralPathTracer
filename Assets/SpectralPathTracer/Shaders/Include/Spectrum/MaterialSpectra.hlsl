/**
 * <summary>
 * A material's reflectance and emission at a path's wavelengths, from a measured table or a fitted sigmoid.
 * </summary>
 */

#ifndef SPT_MATERIAL_SPECTRA_INCLUDED
#define SPT_MATERIAL_SPECTRA_INCLUDED

#include "../GpuData.hlsl"
#include "SampledSpectrum.hlsl"
#include "SigmoidSpectrum.hlsl"
#include "TabulatedSpectrum.hlsl"
#include "LineSpectrum.hlsl"
#include "RgbSpectrum.hlsl"

Texture2DArray<float4> _AlbedoColors; // linear albedo per texel, one slice per texture
Texture2DArray<float4> _AlbedoCoefficients; // the same texels as sigmoid coefficients

SamplerState linear_repeat_sampler; // Unity builds this sampler from its name

/**
 * <summary>
 * A textured albedo's reflectance at the path's wavelengths, blending the four nearest texels after evaluating them.
 * </summary>
 * <param name="slice">The texture's slice in the coefficient array.</param>
 * <param name="uv">Where on the texture the surface was hit.</param>
 * <param name="lambda">One wavelength per lane, in nm.</param>
 * <returns>The reflectance per lane.</returns>
 */
SampledSpectrum TexturedReflectance(uint slice, float2 uv, float4 lambda)
{
    // texel centers sit at half-integers so the four around uv start half a texel back
    float2 texel = uv * ALBEDOTEXTURES_SIZE - 0.5f;
    int2 corner = (int2)floor(texel);
    float2 blend = texel - corner;

    // the sigmoid isn't linear so each texel becomes a spectrum before any blending
    SampledSpectrum reflectance = 0.0f;
    for (uint i = 0u; i < 4u; i++)
    {
        int2 offset = int2(i & 1u, i >> 1u);
        int2 wrapped = (corner + offset) & (ALBEDOTEXTURES_SIZE - 1); // repeats since the size is a power of two
        float weight = (offset.x == 1 ? blend.x : 1.0f - blend.x) * (offset.y == 1 ? blend.y : 1.0f - blend.y);

        float3 color = _AlbedoColors.Load(int4(wrapped, slice, 0)).rgb;
        reflectance += weight * UpsampledSpectrum(color, _AlbedoCoefficients.Load(int4(wrapped, slice, 0)), lambda);
    }


    return reflectance;
}

/**
 * <summary>
 * A material's reflectance at the path's wavelengths.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>The reflectance per lane.</returns>
 */
SampledSpectrum ReflectanceSpectrum(GpuMaterial material, float2 uv, SampledWavelengths wavelengths)
{
#ifdef SPECTRAL
    // a texture wins over a measured table which wins over the sigmoid fitted to the picker color
    SampledSpectrum reflectance = material.AlbedoTexture >= 0
        ? TexturedReflectance((uint)material.AlbedoTexture, uv, wavelengths.Lambda)
        : material.ReflectanceTable >= 0
            ? TabulatedSpectrum((uint)material.ReflectanceTable, wavelengths.Lambda)
            : UpsampledSpectrum(material.Albedo, material.AlbedoSpectrum, wavelengths.Lambda);
#else
    // linear colors average correctly so the hardware filter is fine here
    SampledSpectrum reflectance = material.AlbedoTexture >= 0
        ? float4(_AlbedoColors.SampleLevel(linear_repeat_sampler, float3(uv, material.AlbedoTexture), 0.0f).rgb, 0.0f)
        : float4(material.Albedo, 0.0f);
#endif

    return reflectance;
}

/**
 * <summary>
 * A material's emitted radiance at the path's wavelengths.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>The emitted radiance per lane.</returns>
 */
SampledSpectrum EmissionSpectrum(GpuMaterial material, SampledWavelengths wavelengths)
{
#ifdef SPECTRAL
    // a measured lamp is its own spectrum, while an RGB light's white is D65 with a shape on top
    SampledSpectrum emission = material.LineCount > 0
        ? LineSpectrum((uint)material.LineStart, (uint)material.LineCount, wavelengths.Lambda)
        : material.EmissionTable >= 0
            ? TabulatedSpectrum((uint)material.EmissionTable, wavelengths.Lambda)
            : UpsampledSpectrum(material.Emission, material.EmissionSpectrum, wavelengths.Lambda) * D65Spectrum(wavelengths.Lambda);
#else
    SampledSpectrum emission = float4(material.Emission, 0.0f);
#endif

    return emission;
}

#endif
