/**
 * <summary>
 * Picking a light and a point on it, with the pdfs next-event estimation divides by.
 * </summary>
 */

#ifndef SPT_LIGHTS_INCLUDED
#define SPT_LIGHTS_INCLUDED

#include "SceneData.hlsl"
#include "Sampling/Sampling.hlsl"

struct LightSample
{
    float3 Position;
    float3 Normal; // the light's front normal at the point
    float PdfArea; // per square meter of the light's surface
    int ObjectIndex;
};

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

    pdf = byPower ? _Lights[index].PickProbability : 1.0f / _LightCount;
    return index;
}

/**
 * <summary>
 * Picks a point uniformly over a light's surface.
 * </summary>
 * <param name="light">The light.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <returns>The point, its normal and its area pdf.</returns>
 */
LightSample SampleLightPoint(GpuLight light, float2 u)
{
    float3 local = light.Shape == LIGHTSHAPE_QUAD ? float3(u - 0.5f, 0.0f) : SampleUniformSphere(u);

    LightSample lightSample;
    lightSample.Position = mul(light.ShapeToWorld, float4(local, 1.0f)).xyz;
    lightSample.Normal = ObjectNormal(LoadObject(_Objects, light.ObjectIndex), lightSample.Position);
    lightSample.PdfArea = 1.0f / light.Area;
    lightSample.ObjectIndex = light.ObjectIndex;


    return lightSample;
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

#endif
