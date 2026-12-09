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
#include "Spectrum/SampledSpectrum.hlsl"
#include "Spectrum/SampledWavelengths.hlsl"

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
 * Whether a path is inside glass, by the flag its crossings flip.
 * </summary>
 * <param name="path">The path.</param>
 * <returns>True inside glass.</returns>
 */
bool InGlass(GpuPathState path)
{
    return (path.Flags & PATHFLAGS_IN_GLASS) != 0u;
}

/**
 * <summary>
 * Whether a volume's fog is where a segment runs, inside glass or outside it.
 * </summary>
 * <param name="volume">The volume.</param>
 * <param name="inGlass">True for a segment inside glass.</param>
 * <returns>True if the segment crosses this volume's fog.</returns>
 */
bool VolumeApplies(GpuVolume volume, bool inGlass)
{
    return volume.Placement == VOLUMEPLACEMENT_ANYWHERE || (volume.Placement == VOLUMEPLACEMENT_INSIDE_GLASS) == inGlass;
}

/**
 * <summary>
 * How much a volume's coefficients grow in each lane, relative to 550 nm.
 * </summary>
 * <param name="volume">The volume.</param>
 * <param name="wavelengths">The path's wavelengths, unused in RGB mode.</param>
 * <returns>(550 / lambda)^p per lane, with RGB mode's channels at the sRGB primaries' dominant wavelengths.</returns>
 */
SampledSpectrum FogLaneScale(GpuVolume volume, SampledWavelengths wavelengths)
{
#ifdef SPECTRAL
    float4 lambda = wavelengths.Lambda;
#else
    float4 lambda = float4(612.0f, 549.0f, 465.0f, 549.0f); // red, green and blue, the fourth lane unused
#endif


    return pow(abs(550.0f / lambda), volume.WavelengthExponent); // wavelengths are positive so abs only quiets the compiler
}

/**
 * <summary>
 * The optical depths of extinction and of scattering along a segment, per lane.
 * </summary>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="maxDistance">The segment's length.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="inGlass">True for a segment inside glass.</param>
 * <param name="extinction">sigma_t times the distance inside, summed over the volumes.</param>
 * <param name="scattering">sigma_s times the distance inside, summed over the volumes.</param>
 */
void OpticalDepths(float3 origin, float3 direction, float maxDistance, SampledWavelengths wavelengths, bool inGlass, out SampledSpectrum extinction, out SampledSpectrum scattering)
{
    extinction = 0.0f;
    scattering = 0.0f;
    for (uint i = 0; i < _VolumeCount; i++)
    {
        GpuVolume volume = _Volumes[i];
        float2 range = VolumeInterval(volume, origin, direction, VolumeApplies(volume, inGlass) ? maxDistance : 0.0f);
        SampledSpectrum depth = volume.Extinction * FogLaneScale(volume, wavelengths) * max(range.y - range.x, 0.0f);

        extinction += depth;
        scattering += volume.Albedo * depth;
    }
}

/**
 * <summary>
 * The fraction of light a fixed segment keeps per lane, every fog volume absorbing and scattering it away.
 * </summary>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="maxDistance">The segment's length.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="inGlass">True for a segment inside glass, from the vertex it starts at.</param>
 * <returns>exp(-sigma_t d) per lane, summed over the volumes.</returns>
 */
SampledSpectrum Transmittance(float3 origin, float3 direction, float maxDistance, SampledWavelengths wavelengths, bool inGlass)
{
    SampledSpectrum extinction;
    SampledSpectrum scattering;
    OpticalDepths(origin, direction, maxDistance, wavelengths, inGlass, extinction, scattering);


    return exp(-extinction);
}

/**
 * <summary>
 * Picks one of a path's lanes evenly.
 * </summary>
 * <param name="lanes">The PathFlags lane bits still carrying light.</param>
 * <param name="u">A uniform random number in the range [0, 1).</param>
 * <returns>The lane's index, 0 to 3.</returns>
 */
uint PickLane(uint lanes, float u)
{
    uint target = min((uint)(u * countbits(lanes)), countbits(lanes) - 1u);
    uint lane = 0u;
    uint seen = 0u;
    for (uint k = 0u; k < 4u; k++)
    {
        bool active = (lanes & (PATHFLAGS_LANE0 << k)) != 0u;
        if (active && seen == target)
            lane = k;
        seen += active ? 1u : 0u;
    }


    return lane;
}

/**
 * <summary>
 * Picks where along a segment the fog first scatters it in one lane, each volume racing its own exponential distance.
 * </summary>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="maxDistance">The segment's length.</param>
 * <param name="pixel">The output pixel whose stream seeds the draws.</param>
 * <param name="sampleIndex">The path's sample index.</param>
 * <param name="dimension">The draw's dimension, each volume's index added in its own bits.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="lane">The lane whose coefficients set the distances.</param>
 * <param name="inGlass">True for a segment inside glass.</param>
 * <param name="distance">Where it scatters, or maxDistance.</param>
 * <param name="volumeIndex">The volume that scatters it.</param>
 * <returns>True if the segment scatters before maxDistance.</returns>
 */
bool SampleScatter(float3 origin, float3 direction, float maxDistance, uint2 pixel, uint sampleIndex, uint dimension, SampledWavelengths wavelengths, uint lane, bool inGlass, out float distance, out uint volumeIndex)
{
    distance = maxDistance;
    volumeIndex = 0u;

    // the first scattering overall is the earliest of each volume's first
    for (uint i = 0; i < _VolumeCount; i++)
    {
        GpuVolume volume = _Volumes[i];
        float sigmaS = VolumeApplies(volume, inGlass) ? volume.Extinction * volume.Albedo * FogLaneScale(volume, wavelengths)[lane] : 0.0f;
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
 * Picks where fog first scatters a path's segment, by a lane chosen evenly, among the fog on its side of glass.
 * </summary>
 * <param name="path">The path, whose flags give its lanes and whether it's inside glass.</param>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="reach">The segment's length.</param>
 * <param name="pixel">The output pixel whose stream seeds the draws.</param>
 * <param name="dimension">The draw's dimension.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="distance">Where it scatters, or reach.</param>
 * <param name="volumeIndex">The volume that scatters it.</param>
 * <returns>True if the segment scatters before reach.</returns>
 */
bool SamplePathScatter(GpuPathState path, float3 origin, float3 direction, float reach, uint2 pixel, uint dimension, SampledWavelengths wavelengths, out float distance, out uint volumeIndex)
{
    // the lane draw takes the volume bits no volume uses
    uint lane = PickLane(path.Flags & ALL_LANES, SampleUniform(pixel, path.SampleIndex, dimension | (255u << VOLUME_DIMENSION_SHIFT)));
    bool scatters = SampleScatter(origin, direction, reach, pixel, path.SampleIndex, dimension, wavelengths, lane, InGlass(path), distance, volumeIndex);
    distance = scatters ? distance : reach;


    return scatters;
}

/**
 * <summary>
 * The weight per lane of a sampled segment, spectral MIS over the lane that set its distance.
 * </summary>
 * <param name="path">The path, whose flags give its lanes and whether it's inside glass.</param>
 * <param name="origin">The segment's start.</param>
 * <param name="direction">The segment's unit direction.</param>
 * <param name="distance">Where the segment scattered or reached its surface.</param>
 * <param name="scattered">True if fog scattered it at distance.</param>
 * <param name="volumeIndex">The volume that scattered it.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>f over the mean of every lane's pdf.</returns>
 */
SampledSpectrum PathFlightWeight(GpuPathState path, float3 origin, float3 direction, float distance, bool scattered, uint volumeIndex, SampledWavelengths wavelengths)
{
    SampledSpectrum extinction;
    SampledSpectrum scattering;
    OpticalDepths(origin, direction, distance, wavelengths, InGlass(path), extinction, scattering);

    // a scattering scales light and pdf by that lane's sigma_s
    GpuVolume volume = _Volumes[volumeIndex];
    SampledSpectrum sigmaS = scattered ? volume.Extinction * volume.Albedo * FogLaneScale(volume, wavelengths) : (SampledSpectrum)1.0f;
    SampledSpectrum light = sigmaS * exp(-extinction);
    SampledSpectrum pdf = sigmaS * exp(-scattering);

    // any lane could have set the distance so divide by their mean pdf
    SampledSpectrum lanes = LaneMask(path.Flags);
    float meanPdf = dot(pdf, lanes) / max(dot(lanes, 1.0f), 1.0f);


    return light / max(meanPdf, 1e-30f);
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
