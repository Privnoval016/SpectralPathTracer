/**
 * <summary>
 * Sampling, evaluating and the pdf of each material's BSDF.
 * </summary>
 */

#ifndef SPT_BSDF_INCLUDED
#define SPT_BSDF_INCLUDED

#include "../Common.hlsl"
#include "../GpuData.hlsl"
#include "../Spectrum/MaterialSpectra.hlsl"
#include "../Sampling/Sampling.hlsl"

struct BsdfSample
{
    float3 Direction;
    SampledSpectrum Weight; // f cos / pdf
    float Pdf;
};

/**
 * <summary>
 * Whether a material scatters into single directions that only its own sampling can find.
 * </summary>
 * <param name="material">The material.</param>
 * <returns>True for a delta BSDF such as a mirror.</returns>
 */
bool IsDelta(GpuMaterial material)
{
    return material.Type == MATERIALTYPE_MIRROR || material.Type == MATERIALTYPE_GLASS;
}

/**
 * <summary>
 * Samples a matte bounce over the cosine-weighted hemisphere.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <returns>The bounce direction, its weight and its pdf.</returns>
 */
BsdfSample SampleLambert(GpuMaterial material, float2 uv, float3 facing, SampledWavelengths wavelengths, float2 u)
{
    float3 local = SampleCosineHemisphere(u);

    BsdfSample bsdf;
    bsdf.Direction = LocalToWorld(local, facing);
    bsdf.Weight = ReflectanceSpectrum(material, uv, wavelengths); // f cos / pdf for a Lambertian surface is the albedo
    bsdf.Pdf = CosineHemispherePdf(local.z);
    return bsdf;
}

/**
 * <summary>
 * Reflects the ray about the normal, the one direction a mirror sends light.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="incoming">The direction the ray arrived along.</param>
 * <returns>The reflected direction, its weight and its pdf.</returns>
 */
BsdfSample SampleMirror(GpuMaterial material, float2 uv, float3 facing, SampledWavelengths wavelengths, float3 incoming)
{
    BsdfSample bsdf;
    bsdf.Direction = reflect(incoming, facing); // d - 2 (d . n) n
    bsdf.Weight = ReflectanceSpectrum(material, uv, wavelengths); // the deltas cancel and the 1 / cos cancels the cos
    bsdf.Pdf = 1.0f; // the one direction is always the one picked
    return bsdf;
}

/**
 * <summary>
 * Bends the ray through glass by Snell's law, or reflects it when it can't get out.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="entering">Whether the ray arrived from outside the glass.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="incoming">The direction the ray arrived along.</param>
 * <returns>The refracted or reflected direction, its weight and its pdf.</returns>
 */
BsdfSample SampleGlass(GpuMaterial material, float2 uv, float3 facing, bool entering, SampledWavelengths wavelengths, float3 incoming)
{
    float eta = entering ? 1.0f / material.SurfaceParams.x : material.SurfaceParams.x; // n1 / n2 with air outside
    float3 refracted = refract(incoming, facing, eta);
    bool trapped = dot(refracted, refracted) == 0.0f; // refract gives zero past the critical angle

    BsdfSample bsdf;
    bsdf.Direction = trapped ? reflect(incoming, facing) : refracted;
    bsdf.Weight = ReflectanceSpectrum(material, uv, wavelengths) * (trapped ? 1.0f : eta * eta); // radiance scales by (n1 / n2)^2 crossing over
    bsdf.Pdf = 1.0f; // the one direction is always the one picked
    return bsdf;
}

/**
 * <summary>
 * Samples the direction a path bounces in.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="frontFace">Whether the ray hit the outside of the surface.</param>
 * <param name="incoming">The direction the ray arrived along.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <returns>The bounce direction, its weight and its pdf.</returns>
 */
BsdfSample SampleBsdf(GpuMaterial material, float2 uv, float3 facing, bool frontFace, float3 incoming, SampledWavelengths wavelengths, float2 u)
{
    BsdfSample bsdf;
    if (material.Type == MATERIALTYPE_GLASS)
        bsdf = SampleGlass(material, uv, facing, frontFace, wavelengths, incoming);
    else if (material.Type == MATERIALTYPE_MIRROR)
        bsdf = SampleMirror(material, uv, facing, wavelengths, incoming);
    else
        bsdf = SampleLambert(material, uv, facing, wavelengths, u);

    return bsdf;
}

/**
 * <summary>
 * Evaluates the BSDF for a pair of directions.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="direction">The direction light leaves toward.</param>
 * <returns>The BSDF value f, without the cosine.</returns>
 */
SampledSpectrum EvalBsdf(GpuMaterial material, float2 uv, float3 facing, SampledWavelengths wavelengths, float3 direction)
{
    // no sampled direction lands exactly on a delta
    if (IsDelta(material))
        return (SampledSpectrum)0;

    // light from below the surface never reaches the front
    return dot(facing, direction) > 0.0f ? ReflectanceSpectrum(material, uv, wavelengths) / PI : (SampledSpectrum)0;
}

/**
 * <summary>
 * Computes the pdf SampleBsdf has of picking a direction.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="direction">The sampled direction.</param>
 * <returns>The solid angle pdf.</returns>
 */
float PdfBsdf(GpuMaterial material, float3 facing, float3 direction)
{
    // no sampled direction lands exactly on a delta
    if (IsDelta(material))
        return 0.0f;

    return CosineHemispherePdf(max(0.0f, dot(facing, direction)));
}

#endif
