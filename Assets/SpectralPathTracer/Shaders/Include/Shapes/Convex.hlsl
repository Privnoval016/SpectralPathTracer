/**
 * <summary>
 * Ray intersection and normal for a convex solid, the points inside all of its planes.
 * </summary>
 */

#ifndef SPT_CONVEX_INCLUDED
#define SPT_CONVEX_INCLUDED

static const float CONVEX_FAR = 1e30f; // stands in for infinity without trusting float infinities

/**
 * <summary>
 * Intersects a ray with a convex solid by keeping the last plane it enters and the first it leaves.
 * </summary>
 * <param name="planes">The plane table.</param>
 * <param name="worldToLocal">World space to the solid's local space, where its planes are.</param>
 * <param name="planeStart">The solid's first plane.</param>
 * <param name="planeCount">How many planes it has.</param>
 * <param name="origin">The ray's origin in world space.</param>
 * <param name="direction">The ray's direction in world space.</param>
 * <param name="tMin">The smallest t that counts.</param>
 * <param name="t">The entry, or the exit for a ray that starts inside.</param>
 * <returns>True when the ray passes through the solid.</returns>
 */
bool IntersectConvex(StructuredBuffer<float4> planes, float4x4 worldToLocal, uint planeStart, uint planeCount, float3 origin, float3 direction, float tMin, out float t)
{
    float3 o = mul(worldToLocal, float4(origin, 1.0f)).xyz;
    float3 d = mul(worldToLocal, float4(direction, 0.0f)).xyz;

    float tEnter = -CONVEX_FAR;
    float tExit = CONVEX_FAR;
    bool outside = false; // set when a parallel face already rules the ray out
    for (uint i = 0u; i < planeCount; i++)
    {
        float4 plane = planes[planeStart + i];
        float along = dot(plane.xyz, d);
        float gap = plane.w - dot(plane.xyz, o); // how far inside this face the origin is

        if (along < 0.0f)
            tEnter = max(tEnter, gap / along);
        else if (along > 0.0f)
            tExit = min(tExit, gap / along);
        else
            outside = outside || gap < 0.0f;
    }

    // from outside the entry is the hit and from inside the exit is
    t = tEnter > tMin ? tEnter : tExit;
    return !outside && tEnter <= tExit && t > tMin;
}

/**
 * <summary>
 * The outward normal of the face a point on a convex solid lies on.
 * </summary>
 * <param name="planes">The plane table.</param>
 * <param name="worldToLocal">World space to the solid's local space, where its planes are.</param>
 * <param name="planeStart">The solid's first plane.</param>
 * <param name="planeCount">How many planes it has.</param>
 * <param name="position">A point on the solid's surface in world space.</param>
 * <returns>The normalized world space normal of the face it lies on.</returns>
 */
float3 ConvexNormal(StructuredBuffer<float4> planes, float4x4 worldToLocal, uint planeStart, uint planeCount, float3 position)
{
    float3 local = mul(worldToLocal, float4(position, 1.0f)).xyz;

    // on the surface every n . x - h is at most 0 and the face the point lies on is the one at 0
    float best = -CONVEX_FAR;
    float3 normal = float3(0.0f, 0.0f, 1.0f);
    for (uint i = 0u; i < planeCount; i++)
    {
        float4 plane = planes[planeStart + i];
        float distance = dot(plane.xyz, local) - plane.w;
        if (distance > best)
        {
            best = distance;
            normal = plane.xyz;
        }
    }


    return normalize(mul(transpose(worldToLocal), float4(normal, 0.0f)).xyz); // normals take the inverse transpose
}

#endif
