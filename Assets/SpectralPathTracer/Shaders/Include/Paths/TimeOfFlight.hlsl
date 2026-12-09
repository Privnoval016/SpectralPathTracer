/**
 * <summary>
 * How long light has traveled since a pulse left the lamps, and the window of time a frame keeps.
 * </summary>
 */

#ifndef SPT_TIME_OF_FLIGHT_INCLUDED
#define SPT_TIME_OF_FLIGHT_INCLUDED

#include "../GpuData.hlsl"
#include "../SceneData.hlsl"
#include "../Camera.hlsl"
#include "../Media.hlsl"
#include "../Spectrum/TabulatedSpectrum.hlsl"
#include "../Spectrum/SampledSpectrum.hlsl"
#include "../Spectrum/SampledWavelengths.hlsl"

static const float GROUP_INDEX_STEP = 2.5f; // nm on each side of a wavelength for the index's slope, half the table's spacing

/**
 * <summary>
 * The group index n - lambda dn/dlambda of glass, which sets how fast a pulse crosses it, per lane.
 * </summary>
 * <param name="glass">The glass's material.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>Each lane's group index.</returns>
 */
SampledSpectrum GroupIndex(GpuMaterial glass, SampledWavelengths wavelengths)
{
    SampledSpectrum index = glass.SurfaceParams.xxxx; // glass that doesn't disperse has n_g = n
#ifdef SPECTRAL
    if (glass.SurfaceParams.y >= 0.0f)
    {
        uint table = (uint)glass.SurfaceParams.y;
        float4 lambda = wavelengths.Lambda;
        SampledSpectrum slope = (TabulatedSpectrum(table, lambda + GROUP_INDEX_STEP) - TabulatedSpectrum(table, lambda - GROUP_INDEX_STEP)) / (2.0f * GROUP_INDEX_STEP);
        index = TabulatedSpectrum(table, lambda) - lambda * slope;
    }
#endif


    return index;
}

/**
 * <summary>
 * Adds a segment's travel time to the path, slowed by the group index while it's inside glass.
 * </summary>
 * <param name="path">The path that crossed the segment.</param>
 * <param name="distance">The segment's length in meters.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 */
void AddFlightTime(inout GpuPathState path, float distance, SampledWavelengths wavelengths)
{
    SampledSpectrum index = 1.0f; // air and fog barely slow light
    if (InGlass(path))
    {
        GpuMaterial glass = LoadMaterial(_Materials, path.MediumId);
        if (glass.Type == MATERIALTYPE_GLASS)
            index = GroupIndex(glass, wavelengths);
    }

    path.Time += distance * index;
}

/**
 * <summary>
 * Which lanes of a camera connection arrive within the pulse's window, or every lane when no pulse is on.
 * </summary>
 * <param name="path">The light path being connected.</param>
 * <param name="position">The vertex that connects to the camera.</param>
 * <returns>1 for each lane inside the window and 0 for the rest.</returns>
 */
SampledSpectrum PulseGate(GpuPathState path, float3 position)
{
    SampledSpectrum gate = 1.0f;
    if (_Pulse != 0u)
    {
        // the raw arrival time also counts the last leg to the camera
        SampledSpectrum time = path.Time + (_PulseAtCamera != 0u ? length(CameraRayOrigin() - position) : 0.0f);
        gate = (SampledSpectrum)(abs(time - _PulseElapsed) <= 0.5f * _PulseWindow);
    }


    return gate;
}

#endif
