/**
 * <summary>
 * Multiple importance sampling between camera paths, next-event estimation, light tracing and joins, kept as two running numbers per path.
 * </summary>
 */

#ifndef SPT_MIS_INCLUDED
#define SPT_MIS_INCLUDED

#include "../GpuData.hlsl"
#include "../Lights.hlsl"
#include "../Camera.hlsl"
#include "../Trace.hlsl"
#include "../Spectrum/SampledSpectrum.hlsl"
#include "../Sky.hlsl"

/**
 * <summary>
 * Turns a pdf into what the weights add up, the balance heuristic.
 * </summary>
 * <param name="pdf">A pdf or a ratio of pdfs.</param>
 * <returns>The pdf itself.</returns>
 */
float Mis(float pdf)
{
    return pdf;
}

/**
 * <summary>
 * The share of one strategy's light the strategy view lets through.
 * </summary>
 * <param name="weight">The light's MIS weight.</param>
 * <param name="lightVertices">s, the vertices the strategy takes from the light side.</param>
 * <param name="cameraVertices">t, the vertices it takes from the camera side.</param>
 * <returns>The weight while every strategy shows, the weight or 1 for the strategy shown, and 0 for the rest.</returns>
 */
SampledSpectrum ViewedWeight(SampledSpectrum weight, uint lightVertices, uint cameraVertices)
{
    // t is never 0 so 0 means every strategy shows
    bool everything = _ViewCameraVertices == 0u;
    bool shown = everything || (lightVertices == _ViewLightVertices && cameraVertices == _ViewCameraVertices);
    SampledSpectrum share = everything || _ViewWeighted != 0u ? weight : (SampledSpectrum)1.0f;


    return shown ? share : (SampledSpectrum)0.0f;
}

/**
 * <summary>
 * Starts a camera path's running numbers at the pinhole.
 * </summary>
 * <param name="path">The camera path, changed in place.</param>
 * <param name="cosCamera">The cosine between the ray and the camera's forward axis.</param>
 */
void StartCameraMis(inout GpuPathState path, float cosCamera)
{
    path.MisVcm = Mis(1.0f / CameraDirectionPdf(cosCamera)); // light tracing over the camera, both counted over the whole image
    path.MisVc = 0.0f;
}

/**
 * <summary>
 * Starts a light path's running numbers at its lamp.
 * </summary>
 * <param name="path">The light path, changed in place.</param>
 * <param name="emission">Where the path starts and how it was picked.</param>
 */
void StartLightMis(inout GpuPathState path, LightEmission emission)
{
    float cosLight = dot(emission.Normal, emission.Direction);

    // next-event estimation's pdf joins once the first hit is known
    path.MisVcm = Mis(1.0f / emission.EmissionPdf);
    path.MisVc = emission.Delta ? 0.0f : Mis(cosLight / emission.EmissionPdf); // no bounce ever hits a beam
}

/**
 * <summary>
 * Carries a path's running numbers across the segment it just traveled.
 * </summary>
 * <param name="path">The path, changed in place.</param>
 * <param name="distance">The segment's length.</param>
 * <param name="cosHit">The cosine at the new vertex between its normal and the segment.</param>
 * <param name="parallel">True for a beam's first segment, whose light doesn't spread.</param>
 */
void MisHit(inout GpuPathState path, float distance, float cosHit, bool parallel)
{
    if (!parallel)
        path.MisVcm *= Mis(distance * distance);

    path.MisVcm /= Mis(cosHit);
    path.MisVc /= Mis(cosHit);
}

/**
 * <summary>
 * Carries a light path's running numbers to its first hit, where next-event estimation's pdf of the lamp point is known.
 * </summary>
 * <param name="path">The light path, changed in place.</param>
 * <param name="emission">The path's start, drawn again.</param>
 * <param name="position">The first hit.</param>
 * <param name="distance">The distance from the lamp.</param>
 * <param name="cosHit">The cosine at the hit between its normal and the segment.</param>
 */
void MisFirstLightHit(inout GpuPathState path, LightEmission emission, float3 position, float distance, float cosHit)
{
    GpuLight light = _Lights[emission.LightIndex];
    path.MisVcm *= Mis(emission.PickPdf * LampShare() * NextEventPdfArea(light, emission.Position, emission.Normal, position)); // next-event estimation only picks a lamp after the sky passes


    MisHit(path, distance, cosHit, emission.Delta);
}

/**
 * <summary>
 * Adds the vertex a path just bounced from to its running numbers.
 * </summary>
 * <param name="path">The path, changed in place.</param>
 * <param name="cosOut">The cosine between the vertex's normal and the bounce.</param>
 * <param name="pdf">The pdf per steradian of the bounce.</param>
 * <param name="reversePdf">The pdf per steradian of bouncing back along the path instead.</param>
 * <param name="delta">True at a mirror, glass or metal.</param>
 */
void MisBounce(inout GpuPathState path, float cosOut, float pdf, float reversePdf, bool delta)
{
    // a delta vertex can't be joined so only the strategies behind it carry on
    if (delta)
    {
        path.MisVc *= Mis(cosOut);
        path.MisVcm = 0.0f;
    }
    else
    {
        path.MisVc = Mis(cosOut / pdf) * (path.MisVc * Mis(reversePdf) + path.MisVcm); // a join here is a strategy too
        path.MisVcm = Mis(1.0f / pdf);
    }
}

/**
 * <summary>
 * The share a camera path keeps of the light it finds by hitting a lamp.
 * </summary>
 * <param name="path">The camera path, its numbers carried to the hit.</param>
 * <param name="surface">The lamp's surface.</param>
 * <param name="from">The vertex the path came from.</param>
 * <param name="depth">The hit's depth, 0 when the camera sees the lamp directly.</param>
 * <returns>The weight per lane, 1 outside MIS or for an emitter outside the light table.</returns>
 */
SampledSpectrum LampHitWeight(GpuPathState path, SurfaceHit surface, float3 from, uint depth)
{
    SampledSpectrum others = 0.0f;

    // emitters outside the light table are found by camera paths alone
    if (_Mis != 0u && surface.LightId >= 0)
    {
        GpuLight light = _Lights[surface.LightId];
        float pickPdf = LightPickPdf(surface.LightId);
        float cosLight = dot(surface.Normal, normalize(from - surface.Position));
        float nextEventPdf = pickPdf * LampShare() * NextEventPdfArea(light, surface.Position, surface.Normal, from);

        // seen directly only the lamp's own splat competes
        if (depth == 0u)
            others = Mis(LightStartPdf(light, pickPdf)) * path.MisVcm;
        else
            others = Mis(nextEventPdf) * path.MisVcm + Mis(LightEmissionPdf(light, pickPdf, cosLight)) * path.MisVc;
    }


    return ViewedWeight(1.0f / (1.0f + others), 0u, depth + 2u); // the pinhole and every hit up to the lamp
}

/**
 * <summary>
 * The weight of sky light a camera path finds by escaping, shared with next-event estimation's aim at the photo.
 * </summary>
 * <param name="path">The camera path that escaped.</param>
 * <param name="direction">The direction it left along.</param>
 * <param name="depth">How many hits the path made before escaping.</param>
 * <returns>The weight per lane.</returns>
 */
SampledSpectrum SkyHitWeight(GpuPathState path, float3 direction, uint depth)
{
    SampledSpectrum weight = 1.0f;

    // only a photo sky is aimed at, and never from the camera itself
    if (_EnvironmentPick > 0.0f && depth > 0u)
    {
        if (_Mis != 0u)
            weight = 1.0f / (1.0f + Mis(_EnvironmentPick * EnvironmentPdf(direction)) * path.MisVcm); // light paths never start from the sky
        else if ((path.Flags & PATHFLAGS_SAMPLED_LIGHTS) != 0u)
            weight = 0.0f; // the last vertex's shadow ray already counted the sky
    }


    return ViewedWeight(weight, 0u, depth + 2u);
}

/**
 * <summary>
 * The share next-event estimation keeps of the light it finds.
 * </summary>
 * <param name="path">The camera path, its numbers carried to the shaded vertex.</param>
 * <param name="bsdfPdf">The surface's pdf per steradian of the direction to the light.</param>
 * <param name="reversePdf">The surface's pdf per steradian of the direction back along the path.</param>
 * <param name="lightPdf">Next-event estimation's pdf per steradian with the pick.</param>
 * <param name="emissionPdf">A light path's pdf of starting at the light point toward the surface.</param>
 * <param name="cosSurface">The cosine at the surface toward the light.</param>
 * <param name="cosLight">The cosine at the light toward the surface.</param>
 * <param name="hittable">False for a beam since no bounce can find one.</param>
 * <returns>The weight per lane.</returns>
 */
SampledSpectrum NextEventWeight(GpuPathState path, float bsdfPdf, float reversePdf, float lightPdf, float emissionPdf, float cosSurface, float cosLight, bool hittable)
{
    float hit = hittable ? Mis(bsdfPdf / lightPdf) : 0.0f;
    SampledSpectrum traced = Mis(emissionPdf * cosSurface / (lightPdf * cosLight)) * (path.MisVcm + path.MisVc * Mis(reversePdf));


    return 1.0f / (hit + 1.0f + traced);
}

/**
 * <summary>
 * The share a light vertex keeps of the light it sends to the camera.
 * </summary>
 * <param name="path">The light path, its numbers carried to the vertex.</param>
 * <param name="cameraPdf">The camera's pdf per unit area of the vertex, over the whole image.</param>
 * <param name="reversePdf">The vertex's pdf per steradian of the direction back along the light path.</param>
 * <returns>The weight per lane.</returns>
 */
SampledSpectrum CameraConnectionWeight(GpuPathState path, float cameraPdf, float reversePdf)
{
    SampledSpectrum others = Mis(cameraPdf) * (path.MisVcm + path.MisVc * Mis(reversePdf));
    return 1.0f / (1.0f + others);
}

/**
 * <summary>
 * The share a join between a camera vertex and a light vertex keeps of the light it carries.
 * </summary>
 * <param name="camera">The camera path, its numbers carried to its vertex.</param>
 * <param name="light">The light vertex with its path's numbers.</param>
 * <param name="cameraPdf">The camera vertex's pdf per unit area of the light vertex, bouncing toward it.</param>
 * <param name="cameraReversePdf">The camera vertex's pdf per steradian back along the camera path.</param>
 * <param name="lightPdf">The light vertex's pdf per unit area of the camera vertex, bouncing toward it.</param>
 * <param name="lightReversePdf">The light vertex's pdf per steradian back along the light path.</param>
 * <returns>The weight per lane.</returns>
 */
SampledSpectrum JoinWeight(GpuPathState camera, GpuLightVertex light, float cameraPdf, float cameraReversePdf, float lightPdf, float lightReversePdf)
{
    SampledSpectrum cameraFurther = Mis(cameraPdf) * (light.MisVcm + light.MisVc * Mis(lightReversePdf)); // the camera side reaching the light vertex and past it
    SampledSpectrum lightFurther = Mis(lightPdf) * (camera.MisVcm + camera.MisVc * Mis(cameraReversePdf)); // the light side reaching the camera vertex and past it


    return 1.0f / (cameraFurther + 1.0f + lightFurther);
}

/**
 * <summary>
 * The share a lamp point keeps of the light it sends straight to the camera.
 * </summary>
 * <param name="cameraPdf">The camera's pdf per unit area of the point, over the whole image.</param>
 * <param name="startPdf">The point's pdf per unit area as a light path's start.</param>
 * <returns>The weight.</returns>
 */
float LampConnectionWeight(float cameraPdf, float startPdf)
{
    return 1.0f / (1.0f + Mis(cameraPdf / startPdf));
}

#endif
