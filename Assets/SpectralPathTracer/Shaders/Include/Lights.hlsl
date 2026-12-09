/**
 * <summary>
 * Picking a light and a point on it for next-event estimation, and starting light paths from the lamps.
 * </summary>
 */

#ifndef SPT_LIGHTS_INCLUDED
#define SPT_LIGHTS_INCLUDED

#include "SceneData.hlsl"
#include "Sampling/Sampling.hlsl"
#include "Spectrum/MaterialSpectra.hlsl"
#include "Sampling/Sampler.hlsl"

struct LightEmission
{
    float3 Position;
    float3 Normal; // the light's front normal at the point
    float3 Direction;
    SampledSpectrum Throughput; // the lamp's power over its pick probability
    bool Delta; // one direction so no vertex can reach the camera
    uint LightIndex;
    float PickPdf;
    float EmissionPdf; // the start's pdf per unit area times the direction's per steradian
};

struct LightSample
{
    float3 Position;
    float3 Normal; // the light's front normal at the point
    float Pdf; // per steradian, or 1 for a beam and 0 on a miss
    int MaterialIndex; // where the light's emission lives
};

/**
 * <summary>
 * The share of next-event picks the lamps get, what's left after the sky photo's share.
 * </summary>
 * <returns>The lamps' share, 1 with no photo.</returns>
 */
float LampShare()
{
    return 1.0f - _EnvironmentPick;
}

/**
 * <summary>
 * The probability of picking a light, evenly or by power as the Light Selection setting says.
 * </summary>
 * <param name="index">The light's index.</param>
 * <returns>The probability.</returns>
 */
float LightPickPdf(uint index)
{
    return _LightSelection == LIGHTSELECTION_POWER ? _Lights[index].PickProbability : 1.0f / _LightCount;
}

/**
 * <summary>
 * Picks one of the scene's lights, evenly or by power as the Light Selection setting says.
 * </summary>
 * <param name="u">A uniform random number in the range [0, 1).</param>
 * <param name="pdf">The probability of the light picked.</param>
 * <returns>The light's index.</returns>
 */
uint SelectLight(float u, out float pdf)
{
    float scaled = u * _LightCount;
    uint column = min((uint)scaled, _LightCount - 1u); // u just under 1 can round up to the count

    // the remainder is uniform again inside the column so it decides between the column's two lights
    GpuAliasEntry entry = _LightAlias[column];
    bool byPower = _LightSelection == LIGHTSELECTION_POWER;
    uint index = byPower && scaled - column >= entry.Threshold ? (uint)entry.Alias : column;

    pdf = LightPickPdf(index);
    return index;
}

/**
 * <summary>
 * Converts a pdf per unit area on a light to a pdf per unit solid angle seen from the shaded point.
 * </summary>
 * <param name="pdfArea">The pdf per unit area.</param>
 * <param name="distanceSquared">The squared distance from the shaded point to the light point.</param>
 * <param name="cosLight">The cosine between the light's normal and the direction back to the shaded point.</param>
 * <returns>The pdf per steradian.</returns>
 */
float AreaToSolidAngle(float pdfArea, float distanceSquared, float cosLight)
{
    return pdfArea * distanceSquared / cosLight;
}

/**
 * <summary>
 * A uniform point on a light's surface.
 * </summary>
 * <param name="light">The light.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <returns>The point in world space.</returns>
 */
float3 LightAreaPoint(GpuLight light, float2 u)
{
    float3 local = light.Shape == LIGHTSHAPE_SPHERE ? SampleUniformSphere(u) : float3(u - 0.5f, 0.0f); // quads and beams are squares
    return mul(light.ShapeToWorld, float4(local, 1.0f)).xyz;
}

/**
 * <summary>
 * Picks a point uniformly over a light's surface.
 * </summary>
 * <param name="light">The light.</param>
 * <param name="shadedPoint">The point the light is sampled for.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <returns>The point, its normal and its pdf per steradian.</returns>
 */
LightSample SampleLightArea(GpuLight light, float3 shadedPoint, float2 u)
{
    LightSample lightSample;
    lightSample.Position = LightAreaPoint(light, u);
    lightSample.Normal = ObjectNormal(LoadObject(_Objects, light.ObjectIndex), lightSample.Position);

    float3 toLight = lightSample.Position - shadedPoint;
    float distanceSquared = dot(toLight, toLight);
    float cosLight = dot(lightSample.Normal, -toLight * rsqrt(distanceSquared));
    lightSample.Pdf = AreaToSolidAngle(1.0f / light.Area, distanceSquared, cosLight); // a back face gives a pdf NEE never uses
    return lightSample;
}

/**
 * <summary>
 * One minus the cosine of the half angle of the cone a sphere fills.
 * </summary>
 * <param name="sin2Max">The squared sine of that half angle.</param>
 * <returns>1 - cos, the cone's solid angle over 2 pi.</returns>
 */
float SphereConeSize(float sin2Max)
{
    float cosMax = sqrt(max(0.0f, 1.0f - sin2Max));
    return sin2Max / (1.0f + cosMax); // 1 - cos written so tiny cones keep their digits
}

/**
 * <summary>
 * The pdf per steradian of a direction picked uniformly inside the cone a sphere fills.
 * </summary>
 * <param name="center">The sphere's center.</param>
 * <param name="radius">The sphere's radius.</param>
 * <param name="shadedPoint">A point outside the sphere.</param>
 * <returns>One over the cone's solid angle.</returns>
 */
float SphereConePdf(float3 center, float radius, float3 shadedPoint)
{
    float3 toCenter = center - shadedPoint;
    float sin2Max = radius * radius / dot(toCenter, toCenter);


    return 1.0f / (2.0f * PI * SphereConeSize(sin2Max));
}

/**
 * <summary>
 * Picks a direction uniformly inside the cone a sphere fills and the point it reaches.
 * </summary>
 * <param name="center">The sphere's center.</param>
 * <param name="radius">The sphere's radius.</param>
 * <param name="shadedPoint">A point outside the sphere.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <returns>The point, its normal and its pdf per steradian.</returns>
 */
LightSample SampleSphereCone(float3 center, float radius, float3 shadedPoint, float2 u)
{
    float3 toCenter = center - shadedPoint;
    float sin2Max = radius * radius / dot(toCenter, toCenter);
    float oneMinusCosMax = SphereConeSize(sin2Max);

    // equal steps of cos(theta) hold equal solid angle
    float steps = u.x * oneMinusCosMax;
    float cosTheta = 1.0f - steps;
    float sin2Theta = steps * (2.0f - steps); // (1 - cos)(1 + cos) without the cancellation

    // the triangle shaded point, center and sampled point gives the angle at the center
    float cosAlpha = sin2Theta * rsqrt(sin2Max) + cosTheta * sqrt(max(0.0f, 1.0f - sin2Theta / sin2Max));
    float sinAlpha = sqrt(max(0.0f, 1.0f - cosAlpha * cosAlpha));
    float phi = 2.0f * PI * u.y;

    float3 fromCenter = float3(sinAlpha * cos(phi), sinAlpha * sin(phi), cosAlpha); // around the axis back to the shaded point
    float3 normal = LocalToWorld(fromCenter, -normalize(toCenter));

    LightSample lightSample;
    lightSample.Position = center + radius * normal;
    lightSample.Normal = normal;
    lightSample.Pdf = SphereConePdf(center, radius, shadedPoint);


    return lightSample;
}

/**
 * <summary>
 * The direction a beam's light travels in.
 * </summary>
 * <param name="light">The beam.</param>
 * <returns>The unit direction along the beam's local +z.</returns>
 */
float3 BeamDirection(GpuLight light)
{
    return normalize(mul((float3x3)light.ShapeToWorld, float3(0.0f, 0.0f, 1.0f)));
}

/**
 * <summary>
 * Finds the point of a beam's aperture whose light reaches a shaded point.
 * </summary>
 * <param name="light">The beam.</param>
 * <param name="shadedPoint">The point the light is sampled for.</param>
 * <returns>The aperture point, the beam's direction as its normal, and pdf 1, or pdf 0 outside the beam.</returns>
 */
LightSample SampleBeam(GpuLight light, float3 shadedPoint)
{
    float3 center = mul(light.ShapeToWorld, float4(0.0f, 0.0f, 0.0f, 1.0f)).xyz;
    float3 across = mul((float3x3)light.ShapeToWorld, float3(1.0f, 0.0f, 0.0f)); // the aperture's width
    float3 up = mul((float3x3)light.ShapeToWorld, float3(0.0f, 1.0f, 0.0f)); // and its height
    float3 direction = BeamDirection(light);

    // follow the beam back from the point to the aperture's plane
    float ahead = dot(shadedPoint - center, direction);
    float3 onAperture = shadedPoint - ahead * direction;
    float3 offset = onAperture - center;
    float2 local = float2(dot(offset, across) / dot(across, across), dot(offset, up) / dot(up, up));

    LightSample lightSample;
    lightSample.Position = onAperture;
    lightSample.Normal = direction;
    lightSample.Pdf = ahead > 0.0f && all(abs(local) <= 0.5f) ? 1.0f : 0.0f; // a fixed direction has no density to divide by


    return lightSample;
}

/**
 * <summary>
 * Whether next-event estimation samples a light by the cone it fills, with the sphere it would use.
 * </summary>
 * <param name="light">The light.</param>
 * <param name="shadedPoint">The point the light is sampled for.</param>
 * <param name="center">The sphere's center.</param>
 * <param name="radius">The sphere's radius.</param>
 * <returns>True for a sphere seen from outside.</returns>
 */
bool UsesSphereCone(GpuLight light, float3 shadedPoint, out float3 center, out float radius)
{
    center = mul(light.ShapeToWorld, float4(0.0f, 0.0f, 0.0f, 1.0f)).xyz;
    radius = length(mul((float3x3)light.ShapeToWorld, float3(1.0f, 0.0f, 0.0f))); // spheres in the table are round

    // a cone only exists from outside the sphere
    float3 toCenter = center - shadedPoint;
    return light.Shape == LIGHTSHAPE_SPHERE && dot(toCenter, toCenter) > radius * radius;
}

/**
 * <summary>
 * Picks a point on a light as seen from a shaded point.
 * </summary>
 * <param name="light">The light.</param>
 * <param name="shadedPoint">The point the light is sampled for.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <returns>The point, its normal and its pdf per steradian.</returns>
 */
LightSample SampleLightPoint(GpuLight light, float3 shadedPoint, float2 u)
{
    float3 center;
    float radius;
    bool cone = UsesSphereCone(light, shadedPoint, center, radius);

    LightSample lightSample;
    if (light.Shape == LIGHTSHAPE_BEAM)
        lightSample = SampleBeam(light, shadedPoint);
    else if (cone)
        lightSample = SampleSphereCone(center, radius, shadedPoint, u);
    else
        lightSample = SampleLightArea(light, shadedPoint, u);

    lightSample.MaterialIndex = light.MaterialIndex;
    return lightSample;
}

/**
 * <summary>
 * The pdf per unit area of a light path starting at a point on a light.
 * </summary>
 * <param name="light">The light.</param>
 * <param name="pickPdf">The probability of picking the light.</param>
 * <returns>The pdf, the pick included.</returns>
 */
float LightStartPdf(GpuLight light, float pickPdf)
{
    return pickPdf / light.Area;
}

/**
 * <summary>
 * The pdf of a light path starting at a point on a light and leaving in a direction.
 * </summary>
 * <param name="light">The light.</param>
 * <param name="pickPdf">The probability of picking the light.</param>
 * <param name="cosLight">The cosine between the light's normal and the direction.</param>
 * <returns>Per unit area and steradian, or per unit area for a beam.</returns>
 */
float LightEmissionPdf(GpuLight light, float pickPdf, float cosLight)
{
    float directionPdf = light.Shape == LIGHTSHAPE_BEAM ? 1.0f : CosineHemispherePdf(cosLight); // a beam's one direction has no density
    return LightStartPdf(light, pickPdf) * directionPdf;
}

/**
 * <summary>
 * The pdf per unit area next-event estimation has of a point on a light, the pick left out.
 * </summary>
 * <param name="light">The light.</param>
 * <param name="lightPoint">The point on the light.</param>
 * <param name="lightNormal">The light's normal there.</param>
 * <param name="shadedPoint">The point the light is sampled for.</param>
 * <returns>The pdf, or 1 for a beam whose point follows from the shaded one.</returns>
 */
float NextEventPdfArea(GpuLight light, float3 lightPoint, float3 lightNormal, float3 shadedPoint)
{
    float3 center;
    float radius;
    bool cone = UsesSphereCone(light, shadedPoint, center, radius);

    float3 toLight = lightPoint - shadedPoint;
    float distanceSquared = dot(toLight, toLight);
    float cosLight = abs(dot(lightNormal, toLight)) * rsqrt(distanceSquared);
    float conePdf = SphereConePdf(center, radius, shadedPoint) * cosLight / distanceSquared;


    // a beam's point follows from the shaded point
    return light.Shape == LIGHTSHAPE_BEAM ? 1.0f : cone ? conePdf : 1.0f / light.Area;
}

/**
 * <summary>
 * Picks a light, a point on it and a direction leaving it, for a light path's start.
 * </summary>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="pickU">A uniform random number for the light pick.</param>
 * <param name="pointU">A 2D uniform random sample for the point.</param>
 * <param name="directionU">A 2D uniform random sample for the direction.</param>
 * <returns>Where the path starts, where it goes and what it carries.</returns>
 */
LightEmission SampleLightEmission(SampledWavelengths wavelengths, float pickU, float2 pointU, float2 directionU)
{
    float pickPdf;
    uint index = SelectLight(pickU, pickPdf);
    GpuLight light = _Lights[index];

    LightEmission emission;
    emission.Position = LightAreaPoint(light, pointU);
    emission.Delta = light.Shape == LIGHTSHAPE_BEAM;
    emission.LightIndex = index;
    emission.PickPdf = pickPdf;

    // a beam leaves along its axis while cosine sampling cancels a lambertian lamp's cosine
    if (emission.Delta)
    {
        emission.Normal = BeamDirection(light);
        emission.Direction = emission.Normal;
    }
    else
    {
        emission.Normal = ObjectNormal(LoadObject(_Objects, light.ObjectIndex), emission.Position);
        emission.Direction = LocalToWorld(SampleCosineHemisphere(directionU), emission.Normal);
    }

    // E A / P for a beam and L_e pi A / P for a lamp
    SampledSpectrum emitted = EmissionSpectrum(LoadMaterial(_Materials, light.MaterialIndex), wavelengths);
    emission.Throughput = emitted * (emission.Delta ? 1.0f : PI) * light.Area / pickPdf;
    emission.EmissionPdf = LightEmissionPdf(light, pickPdf, dot(emission.Normal, emission.Direction));


    return emission;
}

/**
 * <summary>
 * Draws the start of a pixel sample's light path, the same every time it's drawn.
 * </summary>
 * <param name="outputPixel">The pixel whose light stream seeds the draw.</param>
 * <param name="sampleIndex">The sample's index.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>Where the path starts, where it goes and what it carries.</returns>
 */
LightEmission DrawLightEmission(uint2 outputPixel, uint sampleIndex, SampledWavelengths wavelengths)
{
    float pickU = SampleLightStream(outputPixel, sampleIndex, 0u, SLOT_LIGHT_PICK);
    float2 pointU = float2(SampleLightStream(outputPixel, sampleIndex, 0u, SLOT_LIGHT_U),
                           SampleLightStream(outputPixel, sampleIndex, 0u, SLOT_LIGHT_V));
    float2 directionU = float2(SampleLightStream(outputPixel, sampleIndex, 0u, SLOT_BSDF_U),
                               SampleLightStream(outputPixel, sampleIndex, 0u, SLOT_BSDF_V));


    return SampleLightEmission(wavelengths, pickU, pointU, directionU);
}

#endif
