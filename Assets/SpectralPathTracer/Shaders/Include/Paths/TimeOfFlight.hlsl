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
#include "PathState.hlsl"
#include "../Materials/Bsdf.hlsl"
#include "../Spectrum/SampledSpectrum.hlsl"
#include "../Spectrum/SampledWavelengths.hlsl"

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
        if (IsGlass(glass))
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
