/**
 * <summary>
 * A vertex that redirects light, a surface by its BSDF or a point in fog by its phase function.
 * </summary>
 */

#ifndef SPT_SCATTERER_INCLUDED
#define SPT_SCATTERER_INCLUDED

#include "../Trace.hlsl"
#include "../Materials/Bsdf.hlsl"
#include "../Media.hlsl"
#include "RayOffset.hlsl"
#include "Phase.hlsl"

struct Scatterer
{
    float3 Position;
    float3 Facing; // the side the path arrived on, unused in fog
    bool InFog;
    GpuMaterial Material;
    float2 Uv;
    float Anisotropy; // the fog's Henyey-Greenstein g
};

/**
 * <summary>
 * The scatterer for a surface hit.
 * </summary>
 * <param name="surface">The hit.</param>
 * <returns>The surface as a scatterer.</returns>
 */
Scatterer SurfaceScatterer(SurfaceHit surface)
{
    Scatterer scatterer = (Scatterer)0;
    scatterer.Position = surface.Position;
    scatterer.Facing = surface.Facing;
    scatterer.Material = surface.Material;
    scatterer.Uv = surface.Uv;


    return scatterer;
}

/**
 * <summary>
 * The scatterer for a point in a fog volume.
 * </summary>
 * <param name="position">The point.</param>
 * <param name="volume">The volume that scatters there.</param>
 * <returns>The point as a scatterer.</returns>
 */
Scatterer FogScatterer(float3 position, GpuVolume volume)
{
    Scatterer scatterer = (Scatterer)0;
    scatterer.Position = position;
    scatterer.InFog = true;
    scatterer.Anisotropy = volume.Anisotropy;


    return scatterer;
}

/**
 * <summary>
 * The scatterer a stored light vertex stands for.
 * </summary>
 * <param name="vertex">The light vertex.</param>
 * <returns>Its surface, or its point in fog.</returns>
 */
Scatterer VertexScatterer(GpuLightVertex vertex)
{
    Scatterer scatterer = (Scatterer)0;
    scatterer.Position = vertex.Position;

    // a fog vertex's object index names its volume
    if ((vertex.Flags & LIGHTVERTEXFLAGS_IN_FOG) != 0u)
    {
        scatterer.InFog = true;
        scatterer.Anisotropy = _Volumes[vertex.ObjectIndex].Anisotropy;
    }
    else
    {
        scatterer.Facing = vertex.Facing;
        scatterer.Material = LoadMaterial(_Materials, LoadObject(_Objects, vertex.ObjectIndex).MaterialIndex);
        scatterer.Uv = vertex.Uv;
    }


    return scatterer;
}

/**
 * <summary>
 * How much light the scatterer sends from one direction of travel into another.
 * </summary>
 * <param name="scatterer">The scatterer.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="incoming">The arriving direction of travel.</param>
 * <param name="outgoing">The leaving direction.</param>
 * <returns>The BSDF, or the phase function in fog.</returns>
 */
SampledSpectrum ScatterValue(Scatterer scatterer, SampledWavelengths wavelengths, float3 incoming, float3 outgoing)
{
    return scatterer.InFog ? (SampledSpectrum)HenyeyGreenstein(dot(incoming, outgoing), scatterer.Anisotropy) : EvalBsdf(scatterer.Material, scatterer.Uv, scatterer.Facing, wavelengths, outgoing);
}

/**
 * <summary>
 * The pdf per steradian of the scatterer picking a leaving direction.
 * </summary>
 * <param name="scatterer">The scatterer.</param>
 * <param name="incoming">The arriving direction of travel.</param>
 * <param name="outgoing">The leaving direction.</param>
 * <returns>The BSDF's pdf, or the phase function in fog.</returns>
 */
float ScatterPdf(Scatterer scatterer, float3 incoming, float3 outgoing)
{
    return scatterer.InFog ? HenyeyGreenstein(dot(incoming, outgoing), scatterer.Anisotropy) : PdfBsdf(scatterer.Material, scatterer.Facing, outgoing);
}

/**
 * <summary>
 * The pdf per steradian of going back along the path instead, as a path from the other side would.
 * </summary>
 * <param name="scatterer">The scatterer.</param>
 * <param name="incoming">The arriving direction of travel.</param>
 * <param name="outgoing">The leaving direction.</param>
 * <returns>The pdf of leaving along -incoming after arriving along -outgoing.</returns>
 */
float ScatterReversePdf(Scatterer scatterer, float3 incoming, float3 outgoing)
{
    return ScatterPdf(scatterer, -outgoing, -incoming);
}

/**
 * <summary>
 * The cosine the geometry term takes at the scatterer.
 * </summary>
 * <param name="scatterer">The scatterer.</param>
 * <param name="direction">A direction leaving or arriving.</param>
 * <returns>|cos| to the surface, or 1 in fog which has no surface to tilt.</returns>
 */
float ScatterCosine(Scatterer scatterer, float3 direction)
{
    return scatterer.InFog ? 1.0f : abs(dot(scatterer.Facing, direction));
}

/**
 * <summary>
 * Whether the scatterer can send light along a direction.
 * </summary>
 * <param name="scatterer">The scatterer.</param>
 * <param name="direction">The leaving direction.</param>
 * <returns>True in fog, or on the side of the surface the path arrived on.</returns>
 */
bool ScattersToward(Scatterer scatterer, float3 direction)
{
    return scatterer.InFog || dot(scatterer.Facing, direction) > 0.0f;
}

/**
 * <summary>
 * Where a ray leaving the scatterer starts.
 * </summary>
 * <param name="scatterer">The scatterer.</param>
 * <returns>The point stepped off its surface, or the point itself in fog.</returns>
 */
float3 ScatterOrigin(Scatterer scatterer)
{
    return scatterer.InFog ? scatterer.Position : OffsetRayOrigin(scatterer.Position, scatterer.Facing);
}

/**
 * <summary>
 * Builds the ray leaving a scatterer.
 * </summary>
 * <param name="ray">The ray that reached it.</param>
 * <param name="scatterer">The surface or point in fog.</param>
 * <param name="surface">The surface hit, read only when the scatterer is a surface.</param>
 * <param name="direction">The direction to leave in.</param>
 * <returns>The ray, stepped off the surface or starting at the point in fog.</returns>
 */
GpuRay LeavingRay(GpuRay ray, Scatterer scatterer, SurfaceHit surface, float3 direction)
{
    // HLSL can't pick between two structs with ?: so the branch is spelled out
    GpuRay leaving = FogRay(ray, scatterer.Position, direction);
    if (!scatterer.InFog)
        leaving = BounceRay(ray, surface, direction);


    return leaving;
}

#endif
