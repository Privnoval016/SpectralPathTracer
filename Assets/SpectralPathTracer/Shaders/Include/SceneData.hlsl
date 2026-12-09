/**
 * <summary>
 * The scene's tables, and the per-shape choice of intersection and normal.
 * </summary>
 */

#ifndef SPT_SCENE_DATA_INCLUDED
#define SPT_SCENE_DATA_INCLUDED

#include "GpuData.hlsl"
#include "Common.hlsl"
#include "Shapes/Quadric.hlsl"
#include "Shapes/Quad.hlsl"
#include "Shapes/Convex.hlsl"
#include "Shapes/Mesh.hlsl"

// bound together by SceneBuffers.Bind
StructuredBuffer<GpuObject> _Objects;
StructuredBuffer<GpuMaterial> _Materials;
StructuredBuffer<float> _Spectra; // measured spectra, SPECTRUMTABLES_COUNT values each
StructuredBuffer<float4> _Lines; // spectral lines: center nm, sigma nm, peak, unused
StructuredBuffer<float> _WavelengthCdf;
Texture2DArray<float4> _AlbedoColors; // linear albedo per texel, one slice per texture
Texture2DArray<float4> _AlbedoCoefficients; // the same texels as sigmoid coefficients // the wavelength distribution's CDF, WAVELENGTH_BINS + 1 values from 0 to 1
uint _ObjectCount;

StructuredBuffer<GpuLight> _Lights; // the objects next-event estimation can aim at
uint _LightCount;
StructuredBuffer<GpuAliasEntry> _LightAlias;

StructuredBuffer<float4> _Planes; // convex faces as (n, h) in each shape's local space

StructuredBuffer<GpuVolume> _Volumes; // fog that dims segments without being hit
uint _VolumeCount;

StructuredBuffer<GpuBvhNode> _MeshNodes; // every mesh's BVH, each tree's nodes together
StructuredBuffer<float4> _MeshTriangles; // corner indices as floats, sorted by leaf
StructuredBuffer<float4> _MeshPositions; // vertex positions in each mesh's local space
StructuredBuffer<float4> _MeshNormals; // vertex normals, zero where a mesh has none

/**
 * <summary>
 * Reads an object record from the scene's object buffer.
 * </summary>
 * <param name="objects">The buffer to read from.</param>
 * <param name="index">The object's index.</param>
 * <returns>The object at the given index.</returns>
 */
GpuObject LoadObject(StructuredBuffer<GpuObject> objects, uint index)
{
    return objects[index];
}

/**
 * <summary>
 * Reads a material from the scene's material table.
 * </summary>
 * <param name="materials">The buffer to read from.</param>
 * <param name="index">The material's index, as stored on an object.</param>
 * <returns>The material at the given index.</returns>
 */
GpuMaterial LoadMaterial(StructuredBuffer<GpuMaterial> materials, uint index)
{
    return materials[index];
}

/**
 * <summary>
 * Computes the intersection of a ray with an object which can be a quadric, a quad, a convex solid or a mesh.
 * </summary>
 * <param name="obj">The object to test for intersection.</param>
 * <param name="origin">The origin of the ray in world space.</param>
 * <param name="direction">The direction of the ray in world space.</param>
 * <param name="tmin">The minimum valid t value for the intersection.</param>
 * <param name="tmax">The farthest t a mesh searches to, which lets it skip far branches.</param>
 * <param name="t">The computed t value for the intersection, if it exists.</param>
 * <param name="primitive">The triangle hit on a mesh, 0 on other shapes.</param>
 * <param name="barycentric">Where on that triangle, 0 on other shapes.</param>
 * <returns>True if the ray intersects the object, false otherwise.</returns>
 */
bool IntersectObject(GpuObject obj, float3 origin, float3 direction, float tmin, float tmax, out float t, out uint primitive, out float2 barycentric)
{
    bool hit = false;
    t = 0.0f;
    primitive = 0u;
    barycentric = 0.0f;
    if (obj.Type == SHAPETYPE_QUADRIC)
        hit = IntersectQuadric(obj.Quadric, origin, direction, tmin, t);
    else if (obj.Type == SHAPETYPE_QUAD)
        hit = IntersectQuad(obj.WorldToLocal, origin, direction, tmin, t);
    else if (obj.Type == SHAPETYPE_CONVEX)
        hit = IntersectConvex(_Planes, obj.WorldToLocal, obj.PlaneStart, obj.PlaneCount, origin, direction, tmin, t);
    else if (obj.Type == SHAPETYPE_MESH && obj.MeshNodeStart >= 0) // a mesh that couldn't be read has no tree
        hit = IntersectMesh(_MeshNodes, _MeshTriangles, _MeshPositions, obj, origin, direction, tmin, tmax, t, primitive, barycentric);

    return hit;
}

/**
 * <summary>
 * Computes the surface normal at a given position on an object which can be a quadric, a quad or a convex solid.
 * Meshes get theirs from the triangle hit instead, in MeshNormals.
 * </summary>
 * <param name="obj">The object to compute the normal for.</param>
 * <param name="position">The position on the object's surface in world space.</param>
 * <returns>The normalized surface normal at the given position.</returns>
 */
float3 ObjectNormal(GpuObject obj, float3 position)
{
    float3 normal = float3(0.0f, 0.0f, 0.0f);
    if (obj.Type == SHAPETYPE_QUADRIC)
        normal = QuadricNormal(obj.Quadric, position);
    else if (obj.Type == SHAPETYPE_QUAD)
        normal = QuadNormal(obj.WorldToLocal, position);
    else if (obj.Type == SHAPETYPE_CONVEX)
        normal = ConvexNormal(_Planes, obj.WorldToLocal, obj.PlaneStart, obj.PlaneCount, position);

    return normal;
}

/**
 * <summary>
 * Computes the texture coordinates of a point on an object, in the way its shape maps them.
 * </summary>
 * <param name="obj">The object the point lies on.</param>
 * <param name="position">The point in world space.</param>
 * <returns>The texture coordinates, from 0 to 1 within one repeat.</returns>
 */
float2 ObjectUv(GpuObject obj, float3 position)
{
    float3 local = mul(obj.WorldToLocal, float4(position, 1.0f)).xyz;

    float2 uv = local.xy + 0.5f; // the quad's unit square runs from -0.5 to 0.5
    if (obj.UvMapping == UVMAPPING_SPHERE)
    {
        float3 direction = normalize(local);
        uv = float2(atan2(direction.x, -direction.z) / (2.0f * PI) + 0.5f, asin(clamp(direction.y, -1.0f, 1.0f)) / PI + 0.5f);
    }
    else if (obj.UvMapping == UVMAPPING_PLANE)
        uv = frac(local.xz); // one repeat per unit of the plane


    return uv;
}

#endif