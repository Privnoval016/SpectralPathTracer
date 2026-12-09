/**
 * <summary>
 * Joining a light vertex to the pinhole camera.
 * </summary>
 */

#ifndef SPT_CAMERA_CONNECTION_INCLUDED
#define SPT_CAMERA_CONNECTION_INCLUDED

#include "../GpuData.hlsl"
#include "../Camera.hlsl"
#include "../Spectrum/SampledSpectrum.hlsl"
#include "RayOffset.hlsl"
#include "../Media.hlsl"

struct CameraConnection
{
    float3 Origin; // the vertex stepped off its surface
    float3 Direction; // toward the pinhole
    float Distance;
    uint PixelIndex;
    SampledSpectrum Contribution; // beta f |cos_v| cos_c W_e / d^2
};

/**
 * <summary>
 * Joins a point to the pinhole, with the pixel it lands on, the ray toward the pinhole and the light it sends there.
 * </summary>
 * <param name="position">The vertex.</param>
 * <param name="facing">The normal on the side the light arrived from.</param>
 * <param name="inFog">True for a point in fog with no surface to tilt or step off.</param>
 * <param name="weight">The light leaving the vertex toward the camera before geometry, beta f.</param>
 * <param name="wavelengths">The path's wavelengths, for the fog on the way.</param>
 * <param name="inGlass">True when the vertex is inside glass.</param>
 * <param name="resolution">The render size in pixels.</param>
 * <param name="connection">The connection, when there is one.</param>
 * <returns>True if the point is on the image, faces the camera and sends light.</returns>
 */
bool ConnectToCamera(float3 position, float3 facing, bool inFog, SampledSpectrum weight, SampledWavelengths wavelengths, bool inGlass, uint2 resolution, out CameraConnection connection)
{
    connection = (CameraConnection)0;

    float2 ndc;
    bool onImage = ProjectToCamera(position, ndc);

    float3 toCamera = CameraRayOrigin() - position;
    float distanceSquared = dot(toCamera, toCamera);
    float3 direction = toCamera * rsqrt(distanceSquared);

    // a diffuse vertex only sends light back out on the side it arrived from
    float cosVertex = inFog ? 1.0f : dot(facing, direction);
    float cosCamera = dot(CameraForward(), -direction);

    bool connects = onImage && cosVertex > 0.0f;
    if (connects)
    {
        uint2 pixel = min((uint2)((ndc * 0.5f + 0.5f) * resolution), resolution - 1u); // ndc just under 1 can round up to the edge
        connection.PixelIndex = pixel.y * resolution.x + pixel.x;
        connection.Contribution = weight * cosVertex * cosCamera * CameraImportance(cosCamera) / distanceSquared * Transmittance(position, direction, sqrt(distanceSquared), wavelengths, inGlass);

        // the visibility ray steps off the surface and stops at the pinhole
        connection.Origin = inFog ? position : OffsetRayOrigin(position, facing);
        float3 segment = CameraRayOrigin() - connection.Origin;
        connection.Distance = length(segment);
        connection.Direction = segment / connection.Distance;
    }


    return connects && any(connection.Contribution > 0.0f);
}

/**
 * <summary>
 * The camera's pdf per unit area of a vertex, counted over the whole image.
 * </summary>
 * <param name="position">The vertex.</param>
 * <param name="facing">The vertex's normal.</param>
 * <param name="inFog">True for a point in fog, whose area pdf needs no cosine.</param>
 * <returns>The pdf a camera ray has of reaching the vertex.</returns>
 */
float CameraPdfArea(float3 position, float3 facing, bool inFog)
{
    float3 toCamera = CameraRayOrigin() - position;
    float distanceSquared = dot(toCamera, toCamera);
    float3 direction = toCamera * rsqrt(distanceSquared);

    float cosVertex = inFog ? 1.0f : abs(dot(facing, direction));
    float cosCamera = dot(CameraForward(), -direction);


    return CameraDirectionPdf(cosCamera) * cosVertex / distanceSquared;
}

/**
 * <summary>
 * Joins a vertex to the camera and packs what the splat needs.
 * </summary>
 * <param name="position">The vertex.</param>
 * <param name="facing">The normal on the side the light arrived from.</param>
 * <param name="inFog">True for a point in fog.</param>
 * <param name="weight">The light leaving the vertex toward the camera before geometry, beta f.</param>
 * <param name="path">The light path, whose lanes decide the color.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="resolution">The render size in pixels.</param>
 * <param name="depth">The light vertex's depth, 0 for the lamp.</param>
 * <param name="splat">The splat ray, empty when the vertex doesn't connect.</param>
 * <returns>True if the vertex connects.</returns>
 */
bool BuildSplatRay(float3 position, float3 facing, bool inFog, SampledSpectrum weight, GpuPathState path, SampledWavelengths wavelengths, uint2 resolution, uint depth, out GpuSplatRay splat)
{
    splat = (GpuSplatRay)0;
    splat.Depth = depth;

    CameraConnection connection;
    bool connects = ConnectToCamera(position, facing, inFog, weight, wavelengths, InGlass(path), resolution, connection);
    if (connects)
    {
        splat.Origin = connection.Origin;
        splat.MaxDistance = connection.Distance;
        splat.Direction = connection.Direction;
        splat.PixelIndex = connection.PixelIndex;
        splat.Color = SampleColor(connection.Contribution, path.Flags, wavelengths); // this connection's own lane share
    }


    return connects;
}

#endif
