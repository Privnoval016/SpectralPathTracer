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

static const float TRACE_REACH = 1e30f; // farther than anything in a scene

struct SurfaceHit
{
    float3 Position;
    float3 Normal;
    float3 Facing; // the normal on the side the ray arrived from
    float3 GeometricFacing; // the flat face's normal on that side, which rays step off
    float3 Across; // across a grating's grooves in the surface, zero on other materials
    bool FrontFace;
    float2 Uv; // where a texture is read
    GpuMaterial Material;
    int LightId; // the hit object's place in the light table, or -1
    uint MaterialIndex; // the hit object's place in the material table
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
    hit.Primitive = 0u;
    hit.Barycentric = 0.0f;
    for (uint i = 0; i < _ObjectCount; i++)
    {
        float t;
        uint primitive;
        float2 barycentric;
        float reach = hit.Hit != 0u ? hit.T : TRACE_REACH; // a mesh stops searching past the nearest hit so far
        bool hitObject = IntersectObject(LoadObject(_Objects, i), ray.Origin, ray.Direction, 0.0f, reach, t, primitive, barycentric);

        if (hitObject && (hit.Hit == 0u || t < hit.T))
        {
            hit.T = t;
            hit.Hit = 1u;
            hit.ObjectIndex = (int)i;
            hit.Primitive = primitive;
            hit.Barycentric = barycentric;
        }
    }

    return hit;
}

/**
 * <summary>
 * The direction across a grating's grooves at a point, in the surface's plane.
 * </summary>
 * <param name="obj">The object the grating is on.</param>
 * <param name="position">The point in world space.</param>
 * <param name="normal">The surface normal there.</param>
 * <param name="circular">Whether the grooves circle the object's origin instead of running along its local x axis.</param>
 * <returns>The unit direction across the grooves, or zero where it has none.</returns>
 */
float3 GrooveAcross(GpuObject obj, float3 position, float3 normal, bool circular)
{
    // the columns of the world-to-local matrix's inverse come from its rows' cross products
    float3 r0 = obj.WorldToLocal[0].xyz;
    float3 r1 = obj.WorldToLocal[1].xyz;
    float3 r2 = obj.WorldToLocal[2].xyz;
    float3x3 localToWorld = transpose(float3x3(cross(r1, r2), cross(r2, r0), cross(r0, r1))) / dot(r0, cross(r1, r2));
    float3 center = -mul(localToWorld, float3(obj.WorldToLocal[0].w, obj.WorldToLocal[1].w, obj.WorldToLocal[2].w));

    // circular grooves are crossed by heading away from the center, straight ones along local x
    float3 across = circular ? position - center : mul(localToWorld, float3(1.0f, 0.0f, 0.0f));
    across -= normal * dot(across, normal);


    return dot(across, across) > 0.0f ? normalize(across) : (float3)0.0f;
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
        float3 geometric = ObjectNormal(hitObject, surface.Position);
        surface.Normal = geometric;
        if (hitObject.Type == SHAPETYPE_MESH)
            MeshNormals(_MeshTriangles, _MeshPositions, _MeshNormals, hitObject, hit.Primitive, hit.Barycentric, geometric, surface.Normal);

        // the flat face decides the side so a smooth normal can't flip it
        surface.FrontFace = dot(geometric, ray.Direction) < 0.0f;
        surface.Facing = surface.FrontFace ? surface.Normal : -surface.Normal;
        surface.GeometricFacing = surface.FrontFace ? geometric : -geometric;
        surface.Material = LoadMaterial(_Materials, hitObject.MaterialIndex);
        surface.MaterialIndex = (uint)hitObject.MaterialIndex;
        surface.Uv = ObjectUv(hitObject, surface.Position);
        if (hitObject.UvMapping == UVMAPPING_MESH)
            surface.Uv = MeshUv(_MeshTriangles, _MeshPositions, _MeshNormals, hit.Primitive, hit.Barycentric);
        surface.LightId = hitObject.LightId;
        if (surface.Material.Type == MATERIALTYPE_GRATING)
            surface.Across = GrooveAcross(hitObject, surface.Position, surface.Normal, surface.Material.SurfaceParams.y > 0.0f);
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
    float3 side = dot(direction, surface.GeometricFacing) > 0.0f ? surface.GeometricFacing : -surface.GeometricFacing;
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
        uint primitive;
        float2 barycentric;
        if (IntersectObject(LoadObject(_Objects, i), origin, direction, 0.0f, maxDistance, t, primitive, barycentric) && t < maxDistance)
            return true;
    }

    return false;
}

#endif
