/**
 * <summary>
 * Triangle meshes: the watertight ray-triangle test, BVH traversal and the normals at a hit.
 * </summary>
 */

#ifndef SPT_MESH_INCLUDED
#define SPT_MESH_INCLUDED

#include "../GpuData.hlsl"

static const uint MESH_STACK_SIZE = 48u; // nodes a ray keeps waiting, more than any tree this build makes holds

/**
 * <summary>
 * Intersects a ray with a triangle so no ray slips between two triangles sharing an edge (Woop, Benthin and Wald 2013).
 * </summary>
 * <param name="origin">The ray's origin.</param>
 * <param name="direction">The ray's direction.</param>
 * <param name="a">The triangle's first corner.</param>
 * <param name="b">The triangle's second corner.</param>
 * <param name="c">The triangle's third corner.</param>
 * <param name="tmin">The nearest t that counts.</param>
 * <param name="tmax">The farthest t that counts.</param>
 * <param name="t">The hit's t along the ray.</param>
 * <param name="barycentric">The hit's weights on b and c.</param>
 * <returns>True if the ray hits the triangle between tmin and tmax.</returns>
 */
bool IntersectTriangle(float3 origin, float3 direction, float3 a, float3 b, float3 c, float tmin, float tmax, out float t, out float2 barycentric)
{
    // the axis the ray runs most along becomes z and the other two keep their winding
    float3 absDirection = abs(direction);
    uint kz = absDirection.x > absDirection.y ? (absDirection.x > absDirection.z ? 0u : 2u) : (absDirection.y > absDirection.z ? 1u : 2u);
    uint kx = (kz + 1u) % 3u;
    uint ky = (kx + 1u) % 3u;
    uint swapped = direction[kz] < 0.0f ? kx : ky;
    kx = direction[kz] < 0.0f ? ky : kx;
    ky = swapped;

    // shear the corners so the ray runs straight down z from the origin
    float sz = 1.0f / direction[kz];
    float sx = direction[kx] * sz;
    float sy = direction[ky] * sz;
    float3 toA = a - origin;
    float3 toB = b - origin;
    float3 toC = c - origin;
    float ax = toA[kx] - sx * toA[kz];
    float ay = toA[ky] - sy * toA[kz];
    float bx = toB[kx] - sx * toB[kz];
    float by = toB[ky] - sy * toB[kz];
    float cx = toC[kx] - sx * toC[kz];
    float cy = toC[ky] - sy * toC[kz];

    // each edge function is the area the ray sees opposite one corner, so mixed signs mean a miss
    float u = cx * by - cy * bx;
    float v = ax * cy - ay * cx;
    float w = bx * ay - by * ax;
    bool mixed = (u < 0.0f || v < 0.0f || w < 0.0f) && (u > 0.0f || v > 0.0f || w > 0.0f);

    float determinant = u + v + w;
    float safe = determinant != 0.0f ? determinant : 1.0f;
    t = sz * (u * toA[kz] + v * toB[kz] + w * toC[kz]) / safe;
    barycentric = float2(v, w) / safe;


    return !mixed && determinant != 0.0f && t > tmin && t < tmax;
}

/**
 * <summary>
 * Intersects a ray with an axis-aligned box.
 * </summary>
 * <param name="low">The box's lowest corner.</param>
 * <param name="high">The box's highest corner.</param>
 * <param name="origin">The ray's origin.</param>
 * <param name="inverseDirection">One over the ray's direction, per axis.</param>
 * <param name="tmin">The nearest t that counts.</param>
 * <param name="tmax">The farthest t that counts.</param>
 * <param name="entry">Where the ray enters the box, no nearer than tmin.</param>
 * <returns>True if the ray crosses the box between tmin and tmax.</returns>
 */
bool HitBox(float3 low, float3 high, float3 origin, float3 inverseDirection, float tmin, float tmax, out float entry)
{
    float3 toLow = (low - origin) * inverseDirection;
    float3 toHigh = (high - origin) * inverseDirection;
    float3 nearSide = min(toLow, toHigh);
    float3 farSide = max(toLow, toHigh);
    entry = max(max(nearSide.x, nearSide.y), max(nearSide.z, tmin));
    float exit = min(min(farSide.x, farSide.y), min(farSide.z, tmax));


    return entry <= exit;
}

/**
 * <summary>
 * Finds a ray's nearest hit on a mesh by walking its BVH in the mesh's local space.
 * </summary>
 * <param name="nodes">The mesh node table.</param>
 * <param name="triangles">The triangle table, corner indices as floats.</param>
 * <param name="positions">The vertex positions.</param>
 * <param name="obj">The mesh's object.</param>
 * <param name="origin">The ray's origin in world space.</param>
 * <param name="direction">The ray's direction in world space.</param>
 * <param name="tmin">The nearest t that counts.</param>
 * <param name="tmax">The farthest t that counts.</param>
 * <param name="t">The nearest hit's t.</param>
 * <param name="primitive">The triangle hit.</param>
 * <param name="barycentric">The hit's weights on the triangle's second and third corners.</param>
 * <returns>True if the ray hits the mesh between tmin and tmax.</returns>
 */
bool IntersectMesh(StructuredBuffer<GpuBvhNode> nodes, StructuredBuffer<float4> triangles, StructuredBuffer<float4> positions, GpuObject obj, float3 origin, float3 direction, float tmin, float tmax, out float t, out uint primitive, out float2 barycentric)
{
    // an affine map keeps the line's parameter so local t is world t
    float3 localOrigin = mul(obj.WorldToLocal, float4(origin, 1.0f)).xyz;
    float3 localDirection = mul((float3x3)obj.WorldToLocal, direction);
    float3 inverseDirection = 1.0f / localDirection;

    t = tmax;
    primitive = 0u;
    barycentric = 0.0f;
    bool hit = false;

    uint stack[MESH_STACK_SIZE];
    uint size = 1u;
    stack[0] = (uint)obj.MeshNodeStart;
    while (size > 0u)
    {
        size--;
        GpuBvhNode node = nodes[stack[size]];
        float entry;

        // t only shrinks so a box past the nearest hit so far is skipped
        if (!HitBox(node.Min, node.Max, localOrigin, inverseDirection, tmin, t, entry))
            continue;

        if (node.Count > 0)
        {
            for (int k = 0; k < node.Count; k++)
            {
                uint index = (uint)(node.LeftOrFirst + k);
                float4 corners = triangles[index];
                float triangleT;
                float2 weights;
                if (IntersectTriangle(localOrigin, localDirection, positions[(uint)corners.x].xyz, positions[(uint)corners.y].xyz, positions[(uint)corners.z].xyz, tmin, t, triangleT, weights))
                {
                    t = triangleT;
                    primitive = index;
                    barycentric = weights;
                    hit = true;
                }
            }
        }
        else if (size + 2u <= MESH_STACK_SIZE)
        {
            uint left = (uint)node.LeftOrFirst;
            float leftEntry;
            float rightEntry;
            bool hitLeft = HitBox(nodes[left].Min, nodes[left].Max, localOrigin, inverseDirection, tmin, t, leftEntry);
            bool hitRight = HitBox(nodes[left + 1u].Min, nodes[left + 1u].Max, localOrigin, inverseDirection, tmin, t, rightEntry);

            // the nearer child goes on top so its hits shrink t before the other is searched
            bool leftFirst = !hitRight || (hitLeft && leftEntry <= rightEntry);
            if (hitLeft && hitRight)
                stack[size++] = leftFirst ? left + 1u : left;
            if (hitLeft || hitRight)
                stack[size++] = leftFirst ? left : left + 1u;
        }
    }


    return hit;
}

/**
 * <summary>
 * The flat and smooth normals of a mesh hit, in world space, the flat one turned to agree with the smooth one.
 * </summary>
 * <param name="triangles">The triangle table.</param>
 * <param name="positions">The vertex positions.</param>
 * <param name="normals">The vertex normals, zero where the mesh has none.</param>
 * <param name="obj">The mesh's object.</param>
 * <param name="primitive">The triangle hit.</param>
 * <param name="barycentric">The hit's weights on the triangle's second and third corners.</param>
 * <param name="geometric">The triangle's own normal.</param>
 * <param name="shading">The vertex normals blended across the triangle.</param>
 */
void MeshNormals(StructuredBuffer<float4> triangles, StructuredBuffer<float4> positions, StructuredBuffer<float4> normals, GpuObject obj, uint primitive, float2 barycentric, out float3 geometric, out float3 shading)
{
    float4 corners = triangles[primitive];
    float3 a = positions[(uint)corners.x].xyz;
    float3 b = positions[(uint)corners.y].xyz;
    float3 c = positions[(uint)corners.z].xyz;
    float3 blended = (1.0f - barycentric.x - barycentric.y) * normals[(uint)corners.x].xyz + barycentric.x * normals[(uint)corners.y].xyz + barycentric.y * normals[(uint)corners.z].xyz;

    // local normals reach world space by the world-to-local matrix transposed
    float3x3 normalToWorld = transpose((float3x3)obj.WorldToLocal);
    float3 flat = normalize(mul(normalToWorld, cross(b - a, c - a)));
    bool smooth = dot(blended, blended) > 0.0f;
    float3 smoothNormal = smooth ? normalize(mul(normalToWorld, blended)) : flat;

    // the vertex normals point out so the winding's sign can't flip glass inside out
    geometric = dot(flat, smoothNormal) < 0.0f ? -flat : flat;
    shading = smoothNormal;
}

/**
 * <summary>
 * The texture coordinates of a mesh hit, blended from its triangle's corners.
 * </summary>
 * <param name="triangles">The triangle table.</param>
 * <param name="positions">The vertex positions, which carry u in w.</param>
 * <param name="normals">The vertex normals, which carry v in w.</param>
 * <param name="primitive">The triangle hit.</param>
 * <param name="barycentric">The hit's weights on the triangle's second and third corners.</param>
 * <returns>The texture coordinates at the hit.</returns>
 */
float2 MeshUv(StructuredBuffer<float4> triangles, StructuredBuffer<float4> positions, StructuredBuffer<float4> normals, uint primitive, float2 barycentric)
{
    float4 corners = triangles[primitive];
    float3 weights = float3(1.0f - barycentric.x - barycentric.y, barycentric.x, barycentric.y);
    float3 u = float3(positions[(uint)corners.x].w, positions[(uint)corners.y].w, positions[(uint)corners.z].w);
    float3 v = float3(normals[(uint)corners.x].w, normals[(uint)corners.y].w, normals[(uint)corners.z].w);


    return float2(dot(weights, u), dot(weights, v));
}

#endif
