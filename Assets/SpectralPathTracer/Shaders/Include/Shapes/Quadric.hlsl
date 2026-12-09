/**
 * <summary>
 * Ray intersection and normal for any quadric surface, spheres and planes included.
 * </summary>
 */

#ifndef SPT_QUADRIC_INCLUDED
#define SPT_QUADRIC_INCLUDED

static const float QUADRIC_EPSILON = 1e-6f;

/**
 * <summary>
 * Computes the intersection of a ray with a quadric surface defined by a 4x4 matrix.
 * </summary>
 * <param name="q">The 4x4 matrix representing the quadric surface.</param>
 * <param name="origin">The origin of the ray in world space.</param>
 * <param name="direction">The direction of the ray in world space.</param>
 * <param name="tMin">The minimum valid t value for the intersection.</param>
 * <param name="t">The computed t value for the intersection, if it exists.</param>
 * <returns>True if the ray intersects the quadric surface, false otherwise.</returns>
 */
bool IntersectQuadric(float4x4 q, float3 origin, float3 direction, float tMin, out float t)
{
    float4 o = float4(origin, 1.0f); // homogeneous coords for the ray origin
    float4 d = float4(direction, 0.0f); // homogeneous coords for the ray direction
    float4 qo = mul(q, o);

    float a = dot(d, mul(q, d)); // quadratic coefficient
    float h = dot(d, qo); // linear coefficient
    float c = dot(o, qo); // constant term
    t = 0.0f;
    bool hit = false; // for some reason unitys hlsl compiler doesnt like having multiple return paths so its easier to have a variable here

    if (abs(a) < QUADRIC_EPSILON)
    {
        // the linear case, ray is tangent to the quadric or parallel to it
        if (abs(h) >= QUADRIC_EPSILON)
        {
            t = -c / (2.0f * h);
            hit = t > tMin;
        }
    }
    else
    {
        float discriminant = h * h - a * c;
        if (discriminant >= 0.0f)
        {
            // dividing by a negative flips the roots, so take the min of the two
            float sqrtDiscriminant = sqrt(discriminant);
            float t0 = min((-h - sqrtDiscriminant) / a, (-h + sqrtDiscriminant) / a);
            float t1 = max((-h - sqrtDiscriminant) / a, (-h + sqrtDiscriminant) / a);

            t = t0 > tMin ? t0 : t1; // closest hit that's in front of the ray origin
            hit = t > tMin;
        }
    }

    return hit;
}

/**
 * <summary>
 * Computes the surface normal of a quadric at a point on it, from the gradient 2Qx.
 * </summary>
 * <param name="q">The 4x4 matrix representing the quadric surface.</param>
 * <param name="position">A point on the surface in world space.</param>
 * <returns>The normalized normal, pointing toward where x^T Q x is positive.</returns>
 */
float3 QuadricNormal(float4x4 q, float3 position)
{
    return normalize(mul(q, float4(position, 1.0f)).xyz);
}

#endif