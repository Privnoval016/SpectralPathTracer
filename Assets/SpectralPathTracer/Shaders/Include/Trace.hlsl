/**
 * <summary>
 * Finds where a ray hits the scene, and rebuilds the surface at that hit.
 * </summary>
 */

#ifndef SPT_TRACE_INCLUDED
#define SPT_TRACE_INCLUDED

#include "Paths/Rays.hlsl"
#include "Paths/RayOffset.hlsl"
#include "SceneData.hlsl"

struct SurfaceHit
{
    float3 Position;
    float3 Normal;
    float3 Facing; // the normal on the side the ray arrived from
    bool FrontFace;
    float2 Uv; // where a texture is read
    GpuMaterial Material;
    int LightId; // the hit object's place in the light table, or -1
};

/**
 * <summary>
 * Finds the nearest object a ray hits.
 * </summary>
 * <param name="ray">The ray to trace.</param>
 * <returns>The hit record, with Hit 0 on a miss.</returns>
 */
GpuHit ClosestHit(GpuRay ray)
{
    GpuHit hit;
    hit.T = 0.0f;
    hit.Hit = 0u;
    hit.ObjectIndex = -1;

    // keep the nearest hit across every object and with no objects the ray misses
    for (uint i = 0; i < _ObjectCount; i++)
    {
        float t;
        bool hitObject = IntersectObject(LoadObject(_Objects, i), ray.Origin, ray.Direction, 0.0f, t);

        if (hitObject && (hit.Hit == 0u || t < hit.T))
        {
            hit.T = t;
            hit.Hit = 1u;
            hit.ObjectIndex = (int)i;
        }
    }

    return hit;
}

/**
 * <summary>
 * Rebuilds the surface a ray hit from the ray and its hit record.
 * </summary>
 * <param name="ray">The ray.</param>
 * <param name="hit">The ray's hit record.</param>
 * <returns>The surface at the hit, zeroed on a miss.</returns>
 */
SurfaceHit BuildSurfaceHit(GpuRay ray, GpuHit hit)
{
    SurfaceHit surface = (SurfaceHit)0;
    surface.FrontFace = true;
    surface.LightId = -1; // a zeroed hit would otherwise claim light 0

    if (hit.Hit != 0u)
    {
        GpuObject hitObject = LoadObject(_Objects, hit.ObjectIndex);
        surface.Position = ray.Origin + hit.T * ray.Direction;
        surface.Normal = ObjectNormal(hitObject, surface.Position);
        surface.FrontFace = dot(surface.Normal, ray.Direction) < 0.0f;
        surface.Facing = surface.FrontFace ? surface.Normal : -surface.Normal;
        surface.Material = LoadMaterial(_Materials, hitObject.MaterialIndex);
        surface.Uv = ObjectUv(hitObject, surface.Position);
        surface.LightId = hitObject.LightId;
    }

    return surface;
}

/**
 * <summary>
 * Sends a ray on from a surface in a new direction.
 * </summary>
 * <param name="ray">The ray that reached the surface.</param>
 * <param name="surface">The surface it hit.</param>
 * <param name="direction">The direction to continue in.</param>
 * <returns>The ray leaving the surface.</returns>
 */
GpuRay BounceRay(GpuRay ray, SurfaceHit surface, float3 direction)
{
    // a transmitted ray leaves from the far side so it doesn't hit the surface it just crossed
    float3 side = dot(direction, surface.Facing) > 0.0f ? surface.Facing : -surface.Facing;
    ray.Origin = OffsetRayOrigin(surface.Position, side);
    ray.Direction = direction;


    return ray;
}

/**
 * <summary>
 * Builds the ray leaving a point in fog that has no surface to step off.
 * </summary>
 * <param name="ray">The ray that reached the point, whose pixel the new ray keeps.</param>
 * <param name="position">The point.</param>
 * <param name="direction">The direction to leave in.</param>
 * <returns>The ray leaving the point.</returns>
 */
GpuRay FogRay(GpuRay ray, float3 position, float3 direction)
{
    ray.Origin = position;
    ray.Direction = direction;


    return ray;
}

/**
 * <summary>
 * Whether anything lies between a ray's origin and a distance along it.
 * </summary>
 * <param name="origin">The ray's origin.</param>
 * <param name="direction">The ray's unit direction.</param>
 * <param name="maxDistance">How far along the ray to look.</param>
 * <returns>True when some object is hit closer than the distance.</returns>
 */
bool Occluded(float3 origin, float3 direction, float maxDistance)
{
    // any hit before the light blocks it so the first one found is enough
    for (uint i = 0; i < _ObjectCount; i++)
    {
        float t;
        if (IntersectObject(LoadObject(_Objects, i), origin, direction, 0.0f, t) && t < maxDistance)
            return true;
    }

    return false;
}

#endif
