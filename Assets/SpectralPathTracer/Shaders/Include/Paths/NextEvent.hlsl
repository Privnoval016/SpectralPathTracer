/**
 * <summary>
 * Next-event estimation which aims a shadow ray from a surface at a point on a light.
 * </summary>
 */

#ifndef SPT_NEXT_EVENT_INCLUDED
#define SPT_NEXT_EVENT_INCLUDED

#include "../Trace.hlsl"
#include "../Lights.hlsl"
#include "../Materials/Bsdf.hlsl"
#include "RayOffset.hlsl"
#include "Mis.hlsl"
#include "../Media.hlsl"
#include "Scatterer.hlsl"

/**
 * <summary>
 * Picks a direction toward the sky photo and works out the light it sends to a scatterer if nothing is in the way.
 * </summary>
 * <param name="scatterer">The surface or point in fog being shaded.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="path">The camera path before this surface's bounce.</param>
 * <param name="incoming">The direction the path arrived along.</param>
 * <param name="depth">The surface's depth along the camera path.</param>
 * <param name="u">The point on the photo.</param>
 * <param name="shadow">The shadow ray, with the light it adds if it escapes.</param>
 * <returns>True when the sample can add light so its shadow ray is worth tracing.</returns>
 */
bool SampleSkyLight(Scatterer scatterer, SampledWavelengths wavelengths, GpuPathState path, float3 incoming, uint depth, float2 u, out GpuShadowRay shadow)
{
    shadow = (GpuShadowRay)0;

    float directionPdf;
    float3 direction = SampleEnvironment(u, directionPdf);
    float cosSurface = ScatterCosine(scatterer, direction);

    bool facing = ScattersToward(scatterer, direction) && directionPdf > 0.0f;
    if (facing)
    {
        SampledSpectrum f = ScatterValue(scatterer, wavelengths, incoming, direction);
        float pdf = directionPdf * _EnvironmentPick; // per steradian with the sky's pick
        shadow.Contribution = path.Throughput * f * SkySpectrum(direction, wavelengths) * cosSurface / pdf * Transmittance(scatterer.Position, direction, FAR_DISTANCE, wavelengths, InGlass(path));

        // only an escaping bounce can find the same light, light paths never start from the sky
        if (_Mis != 0u)
        {
            SampledSpectrum weight = NextEventWeight(path, ScatterPdf(scatterer, incoming, direction), 0.0f, pdf, 0.0f, cosSurface, 1.0f, true);
            shadow.Contribution *= ViewedWeight(weight, 1u, depth + 2u);
        }

        shadow.Origin = ScatterOrigin(scatterer);
        shadow.Direction = direction;
        shadow.MaxDistance = FAR_DISTANCE; // the sky is behind everything
    }


    return facing && any(shadow.Contribution > 0.0f);
}

/**
 * <summary>
 * Picks a lamp and a point on it, and works out the light it sends to a scatterer if nothing is in the way.
 * </summary>
 * <param name="scatterer">The surface or point in fog being shaded.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="path">The camera path before this surface's bounce.</param>
 * <param name="incoming">The direction the path arrived along.</param>
 * <param name="depth">The surface's depth along the camera path.</param>
 * <param name="u">The light pick in x and the point on it in y and z.</param>
 * <param name="shadow">The shadow ray, with the light it adds if it reaches the light.</param>
 * <returns>True when the sample can add light so its shadow ray is worth tracing.</returns>
 */
bool SampleLampLight(Scatterer scatterer, SampledWavelengths wavelengths, GpuPathState path, float3 incoming, uint depth, float3 u, out GpuShadowRay shadow)
{
    shadow = (GpuShadowRay)0;

    float lightPdf;
    GpuLight light = _Lights[SelectLight(u.x, lightPdf)];
    LightSample lightSample = SampleLightPoint(light, scatterer.Position, u.yz);

    float3 toLight = lightSample.Position - scatterer.Position;
    float distanceSquared = dot(toLight, toLight);
    float3 direction = toLight * rsqrt(distanceSquared);

    float cosSurface = ScatterCosine(scatterer, direction);
    float cosLight = dot(lightSample.Normal, -direction);

    // light from below can't reach the front and a light's back gives off nothing
    bool facing = ScattersToward(scatterer, direction) && cosLight > 0.0f && lightSample.Pdf > 0.0f; // a beam that misses the point has no pdf
    if (facing)
    {
        GpuMaterial lightMaterial = LoadMaterial(_Materials, lightSample.MaterialIndex);
        SampledSpectrum emitted = EmissionSpectrum(lightMaterial, wavelengths);
        SampledSpectrum f = ScatterValue(scatterer, wavelengths, incoming, direction);

        float pdf = lightSample.Pdf * lightPdf * LampShare(); // per steradian with the light's pick
        shadow.Contribution = path.Throughput * f * emitted * cosSurface / pdf * Transmittance(scatterer.Position, direction, sqrt(distanceSquared), wavelengths, InGlass(path));

        // lamp hits and light paths can find the same light
        if (_Mis != 0u)
        {
            float bsdfPdf = ScatterPdf(scatterer, incoming, direction);
            float reversePdf = ScatterReversePdf(scatterer, incoming, direction);
            float emissionPdf = LightEmissionPdf(light, lightPdf, cosLight);
            SampledSpectrum weight = NextEventWeight(path, bsdfPdf, reversePdf, pdf, emissionPdf, cosSurface, cosLight, light.Shape != LIGHTSHAPE_BEAM);
            shadow.Contribution *= ViewedWeight(weight, 1u, depth + 2u); // the lamp point, and the pinhole up to this surface
        }

        // both ends step off their surfaces so neither one counts as a blocker
        float3 origin = ScatterOrigin(scatterer);
        float3 target = OffsetRayOrigin(lightSample.Position, lightSample.Normal);
        float3 segment = target - origin;

        shadow.MaxDistance = length(segment);
        shadow.Origin = origin;
        shadow.Direction = segment / shadow.MaxDistance;
    }


    return facing && any(shadow.Contribution > 0.0f);
}

/**
 * <summary>
 * Aims next-event estimation at the sky photo or at a lamp, by their shares of the picks.
 * </summary>
 * <param name="scatterer">The surface or point in fog being shaded.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="path">The camera path before this surface's bounce.</param>
 * <param name="incoming">The direction the path arrived along.</param>
 * <param name="depth">The surface's depth along the camera path.</param>
 * <param name="u">The pick in x and the point on the light in y and z.</param>
 * <param name="shadow">The shadow ray, with the light it adds if nothing blocks it.</param>
 * <returns>True when the sample can add light so its shadow ray is worth tracing.</returns>
 */
bool SampleDirectLight(Scatterer scatterer, SampledWavelengths wavelengths, GpuPathState path, float3 incoming, uint depth, float3 u, out GpuShadowRay shadow)
{
    // the photo takes its share first, and the rest of u.x picks a lamp
    bool found;
    if (u.x < _EnvironmentPick)
        found = SampleSkyLight(scatterer, wavelengths, path, incoming, depth, u.yz, shadow);
    else
        found = SampleLampLight(scatterer, wavelengths, path, incoming, depth, float3((u.x - _EnvironmentPick) / (1.0f - _EnvironmentPick), u.yz), shadow);


    return found;
}

#endif
