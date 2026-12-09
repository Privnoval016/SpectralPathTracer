/**
 * <summary>
 * Fog volumes and the light a segment keeps after crossing them.
 * </summary>
 */

#ifndef SPT_MEDIA_INCLUDED
#define SPT_MEDIA_INCLUDED

#include "SceneData.hlsl"
#include "Sampling/Sampler.hlsl"
#include "Sampling/Sampling.hlsl"

static const float ESCAPE_DISTANCE = 1e30f; // past every fog volume, for a ray that leaves the scene

/**
 * <summary>
 * Where a line enters and leaves the cube from -0.5 to 0.5 on each axis.
 * </summary>
 * <param name="origin">The line's origin in the cube's space.</param>
 * <param name="direction">The line's direction in the cube's space.</param>
 * <returns>The entry and exit parameters, the exit below the entry when the line misses.</returns>
 */
float2 BoxInterval(float3 origin, float3 direction)
{
    // a zero component turns into infinity which the slabs handle
    float3 inverse = 1.0f / direction;
    float3 toLow = (-0.5f - origin) * inverse;
    float3 toHigh = (0.5f - origin) * inverse;
    float3 nearSide = min(toLow, toHigh);
    float3 farSide = max(toLow, toHigh);


    return float2(max(max(nearSide.x, nearSide.y), nearSide.z), min(min(farSide.x, farSide.y), farSide.z));
}

/**
 * <summary>
 * Where a line enters and leaves the sphere of radius 0.5 around the origin.
 * </summary>
 * <param name="origin">The line's origin in the sphere's space.</param>
 * <param name="direction">The line's direction in the sphere's space.</param>
 * <returns>The entry and exit parameters, the exit below the entry when the line misses.</returns>
 */
float2 SphereInterval(float3 origin, float3 direction)
{
    // |origin + t direction|^2 = 0.25 as a quadratic in t
    float a = dot(direction, direction);
    float b = dot(origin, direction);
    float c = dot(origin, origin) - 0.25f;
    float discriminant = b * b - a * c;
    float root = sqrt(max(discriminant, 0.0f));


    return discriminant < 0.0f ? float2(1.0f, 0.0f) : float2(-b - root, -b + root) / a;
}

/**
 * <summary>
 * The stretch of a segment that lies inside a fog volume.
 * </summary>
 * <param name="volume">The volume.</param>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="maxDistance">The segment's length.</param>
 * <returns>The entry and exit distances along the segment, the exit below the entry when it misses.</returns>
 */
float2 VolumeInterval(GpuVolume volume, float3 origin, float3 direction, float maxDistance)
{
    // an affine map keeps the line's parameter so local t is world distance
    float3 localOrigin = mul(volume.WorldToLocal, float4(origin, 1.0f)).xyz;
    float3 localDirection = mul((float3x3)volume.WorldToLocal, direction);

    float2 range = volume.Shape == VOLUMESHAPE_SPHERE ? SphereInterval(localOrigin, localDirection) : BoxInterval(localOrigin, localDirection);


    return float2(max(range.x, 0.0f), min(range.y, maxDistance));
}

/**
 * <summary>
 * The fraction of light a segment keeps after crossing every fog volume, by Beer-Lambert.
 * </summary>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="maxDistance">The segment's length, or a huge value for a ray that leaves the scene.</param>
 * <param name="absorptionOnly">True to count only absorption, for a segment whose scattering was sampled.</param>
 * <returns>exp(-sigma d) summed over the volumes, 1 with no fog.</returns>
 */
float Attenuation(float3 origin, float3 direction, float maxDistance, bool absorptionOnly)
{
    float opticalDepth = 0.0f;
    for (uint i = 0; i < _VolumeCount; i++)
    {
        GpuVolume volume = _Volumes[i];
        float2 range = VolumeInterval(volume, origin, direction, maxDistance);
        float sigma = absorptionOnly ? volume.Extinction * (1.0f - volume.Albedo) : volume.Extinction;
        opticalDepth += sigma * max(range.y - range.x, 0.0f);
    }


    return exp(-opticalDepth);
}

/**
 * <summary>
 * The fraction of light a fixed segment keeps, every fog volume absorbing and scattering it away.
 * </summary>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="maxDistance">The segment's length.</param>
 * <returns>exp(-sigma_t d) summed over the volumes.</returns>
 */
float Transmittance(float3 origin, float3 direction, float maxDistance)
{
    return Attenuation(origin, direction, maxDistance, false);
}

/**
 * <summary>
 * Picks where along a segment the fog first scatters it, each volume racing its own exponential distance.
 * </summary>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="maxDistance">The segment's length.</param>
 * <param name="pixel">The output pixel whose stream seeds the draws.</param>
 * <param name="sampleIndex">The path's sample index.</param>
 * <param name="dimension">The draw's dimension, each volume's index added in its own bits.</param>
 * <param name="distance">Where it scatters, or maxDistance.</param>
 * <param name="volumeIndex">The volume that scatters it.</param>
 * <returns>True if the segment scatters before maxDistance.</returns>
 */
bool SampleScatter(float3 origin, float3 direction, float maxDistance, uint2 pixel, uint sampleIndex, uint dimension, out float distance, out uint volumeIndex)
{
    distance = maxDistance;
    volumeIndex = 0u;

    // the first scattering overall is the earliest of each volume's first
    for (uint i = 0; i < _VolumeCount; i++)
    {
        GpuVolume volume = _Volumes[i];
        float sigmaS = volume.Extinction * volume.Albedo;
        float2 range = VolumeInterval(volume, origin, direction, maxDistance);

        float u = SampleUniform(pixel, sampleIndex, dimension | (i << VOLUME_DIMENSION_SHIFT));
        float t = range.x - log(1.0f - u) / max(sigmaS, 1e-30f);
        if (sigmaS > 0.0f && range.y > range.x && t < range.y && t < distance)
        {
            distance = t;
            volumeIndex = i;
        }
    }


    return distance < maxDistance;
}

/**
 * <summary>
 * Picks where fog first scatters a path's segment, with no fog inside glass.
 * </summary>
 * <param name="path">The path, whose flags say whether it's inside glass.</param>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="reach">The segment's length.</param>
 * <param name="pixel">The output pixel whose stream seeds the draws.</param>
 * <param name="dimension">The draw's dimension.</param>
 * <param name="distance">Where it scatters, or reach.</param>
 * <param name="volumeIndex">The volume that scatters it.</param>
 * <returns>True if the segment scatters before reach.</returns>
 */
bool SamplePathScatter(GpuPathState path, float3 origin, float3 direction, float reach, uint2 pixel, uint dimension, out float distance, out uint volumeIndex)
{
    bool inGlass = (path.Flags & PATHFLAGS_IN_GLASS) != 0u;
    bool scatters = SampleScatter(origin, direction, inGlass ? 0.0f : reach, pixel, path.SampleIndex, dimension, distance, volumeIndex);
    distance = scatters ? distance : reach;


    return scatters;
}

/**
 * <summary>
 * The absorption a path's segment takes from fog up to a distance, none inside glass.
 * </summary>
 * <param name="path">The path, whose flags say whether it's inside glass.</param>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="distance">How far along the segment.</param>
 * <returns>exp(-sigma_a d) over the volumes, or 1 inside glass.</returns>
 */
float PathAbsorption(GpuPathState path, float3 origin, float3 direction, float distance)
{
    return (path.Flags & PATHFLAGS_IN_GLASS) != 0u ? 1.0f : Attenuation(origin, direction, distance, true);
}

/**
 * <summary>
 * Flips whether a path is inside glass when its bounce crosses the surface.
 * </summary>
 * <param name="path">The path, changed in place.</param>
 * <param name="facing">The surface's normal on the side the path arrived from.</param>
 * <param name="direction">The bounce's direction.</param>
 */
void CrossSurface(inout GpuPathState path, float3 facing, float3 direction)
{
    // a bounce to the far side went through the surface
    if (dot(direction, facing) < 0.0f)
        path.Flags ^= PATHFLAGS_IN_GLASS;
}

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
