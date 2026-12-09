/**
 * <summary>
 * The ray from the pinhole camera through any point on the image.
 * </summary>
 */

#ifndef SPT_CAMERA_INCLUDED
#define SPT_CAMERA_INCLUDED

#include "GpuData.hlsl"

/**
 * <summary>
 * Computes the origin of the camera ray in world space.
 * </summary>
 * <returns>The origin of the camera ray in world space.</returns>
 */
float3 CameraRayOrigin()
{
    return mul(_CameraToWorld, float4(0.0f, 0.0f, 0.0f, 1.0f)).xyz;
}

/**
 * <summary>
 * Computes the direction of a ray from the camera through a pixel in normalized device coordinates.
 * </summary>
 * <param name="ndc">The normalized device coordinates of the pixel, where (-1,-1) is the bottom-left and (1,1) is the top-right.</param>
 * <returns>The normalized direction of the ray in world space.</returns>
 */
float3 CameraRayDirection(float2 ndc)
{
    float3 local = float3(ndc.x * _AspectRatio * _TanHalfFov, ndc.y * _TanHalfFov, 1.0f);
    return normalize(mul(_CameraToWorld, float4(local, 0.0f)).xyz);
}

/**
 * <summary>
 * Computes the camera's forward direction in world space.
 * </summary>
 * <returns>The normalized direction the camera looks along.</returns>
 */
float3 CameraForward()
{
    return normalize(mul(_CameraToWorld, float4(0.0f, 0.0f, 1.0f, 0.0f)).xyz);
}

/**
 * <summary>
 * Finds where a point lands on the image.
 * </summary>
 * <param name="position">The point in world space.</param>
 * <param name="ndc">The point's normalized device coordinates, where (-1,-1) is the bottom-left and (1,1) is the top-right.</param>
 * <returns>True if the point is in front of the camera and inside the image.</returns>
 */
bool ProjectToCamera(float3 position, out float2 ndc)
{
    // a row vector times the matrix applies its transpose
    float3 local = mul(position - CameraRayOrigin(), (float3x3)_CameraToWorld);

    // dividing by z lands the point on the plane at z = 1
    ndc = local.xy / (local.z * float2(_AspectRatio * _TanHalfFov, _TanHalfFov));


    return local.z > 0.0f && all(abs(ndc) < 1.0f);
}

/**
 * <summary>
 * How much a direction through the pinhole counts toward the image.
 * </summary>
 * <param name="cosCamera">The cosine between the direction and the camera's forward axis.</param>
 * <returns>W_e = 1 / (A cos^4) with A the image plane's area at z = 1.</returns>
 */
float CameraImportance(float cosCamera)
{
    float imageArea = 4.0f * _AspectRatio * _TanHalfFov * _TanHalfFov; // 2 aspect tan by 2 tan
    float cos2 = cosCamera * cosCamera;


    return 1.0f / (imageArea * cos2 * cos2);
}

/**
 * <summary>
 * The pdf per steradian of a camera ray's direction, counted over the whole image.
 * </summary>
 * <param name="cosCamera">The cosine between the direction and the camera's forward axis.</param>
 * <returns>1 / (A cos^3), the importance times one cosine.</returns>
 */
float CameraDirectionPdf(float cosCamera)
{
    return CameraImportance(cosCamera) * cosCamera;
}

#endif