/**
 * <summary>
 * The bounce both camera and light paths take after a vertex, shared so the two shade kernels can't drift apart.
 * </summary>
 */

#ifndef SPT_BOUNCE_INCLUDED
#define SPT_BOUNCE_INCLUDED

#include "../GpuData.hlsl"
#include "../Materials/Bsdf.hlsl"
#include "PathState.hlsl"
#include "Phase.hlsl"
#include "Scatterer.hlsl"
#include "Mis.hlsl"

/**
 * <summary>
 * Dims a path that just crossed absorbing glass by how far it went inside.
 * </summary>
 * <param name="path">The path, changed in place.</param>
 * <param name="surface">The surface it reached.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="distance">How far it traveled to get there.</param>
 */
void AbsorbInGlass(inout GpuPathState path, SurfaceHit surface, SampledWavelengths wavelengths, float distance)
{
    // light crossing absorbing glass fades with the distance it traveled inside
    if (!surface.FrontFace && IsAbsorbing(surface.Material))
        path.Throughput *= GlassTransmittance(surface.Material, surface.Uv, wavelengths, distance);
}

/**
 * <summary>
 * Picks where a path goes next from a surface or a point in fog, and updates its weight, MIS numbers and glass flag.
 * </summary>
 * <param name="path">The path, changed in place.</param>
 * <param name="ray">The ray that reached the vertex.</param>
 * <param name="scatterer">The surface or point in fog.</param>
 * <param name="surface">The surface hit, read only when the scatterer is a surface.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <param name="importance">Whether the path carries light from a lamp instead of gathering it for the camera.</param>
 * <returns>The direction to leave in.</returns>
 */
float3 SampleOnward(inout GpuPathState path, GpuRay ray, Scatterer scatterer, SurfaceHit surface, SampledWavelengths wavelengths, float2 u, bool importance)
{
    // a phase function is sampled exactly so its weight is 1
    float3 direction = SampleHenyeyGreenstein(ray.Direction, scatterer.Anisotropy, u);
    if (scatterer.InFog && _Mis != 0u)
    {
        float phasePdf = ScatterPdf(scatterer, ray.Direction, direction);
        MisBounce(path, 1.0f, phasePdf, phasePdf, false);
    }

    if (!scatterer.InFog)
    {
        BsdfSample bsdf = SampleBsdf(surface.Material, surface.Uv, surface.Facing, surface.FrontFace, ray.Direction, wavelengths, u, importance, surface.Across);
        if (_Mis != 0u)
            MisBounce(path, abs(dot(surface.Facing, bsdf.Direction)), bsdf.Pdf, PdfBsdf(surface.Material, surface.Facing, -ray.Direction), IsDelta(surface.Material));

        // past dispersive glass only the hero's direction is right so the other wavelengths end here
        if (bsdf.SingleLane)
            KeepHeroOnly(path);
        path.Throughput *= bsdf.Weight;
        direction = bsdf.Direction;
        CrossSurface(path, surface.GeometricFacing, direction);
        if (InGlass(path))
            path.MediumId = surface.MaterialIndex; // which glass sets the pulse's speed inside
    }


    return direction;
}

#endif
