/**
 * <summary>
 * Sampling, evaluating and the pdf of each material's BSDF.
 * </summary>
 */

#ifndef SPT_BSDF_INCLUDED
#define SPT_BSDF_INCLUDED

#include "../Common.hlsl"
#include "../GpuData.hlsl"
#include "../Spectrum/MaterialSpectra.hlsl"
#include "../Sampling/Sampling.hlsl"
#include "Complex.hlsl"

struct BsdfSample
{
    float3 Direction;
    SampledSpectrum Weight; // f cos / pdf
    float Pdf;
    bool SingleLane; // set when only the hero's direction is right, at dispersive glass
};

/**
 * <summary>
 * Whether a material scatters into single directions that only its own sampling can find.
 * </summary>
 * <param name="material">The material.</param>
 * <returns>True for a delta BSDF such as a mirror.</returns>
 */
bool IsDelta(GpuMaterial material)
{
    return material.Type == MATERIALTYPE_MIRROR || material.Type == MATERIALTYPE_GLASS || material.Type == MATERIALTYPE_METAL || material.Type == MATERIALTYPE_THIN_FILM || material.Type == MATERIALTYPE_GRATING;
}

/**
 * <summary>
 * Samples a matte bounce over the cosine-weighted hemisphere.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <returns>The bounce direction, its weight and its pdf.</returns>
 */
BsdfSample SampleLambert(GpuMaterial material, float2 uv, float3 facing, SampledWavelengths wavelengths, float2 u)
{
    float3 local = SampleCosineHemisphere(u);

    BsdfSample bsdf;
    bsdf.Direction = LocalToWorld(local, facing);
    bsdf.Weight = ReflectanceSpectrum(material, uv, wavelengths); // f cos / pdf for a Lambertian surface is the albedo
    bsdf.Pdf = CosineHemispherePdf(local.z);
    bsdf.SingleLane = false;
    return bsdf;
}

/**
 * <summary>
 * Reflects the ray about the normal, the one direction a mirror sends light.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="incoming">The direction the ray arrived along.</param>
 * <returns>The reflected direction, its weight and its pdf.</returns>
 */
BsdfSample SampleMirror(GpuMaterial material, float2 uv, float3 facing, SampledWavelengths wavelengths, float3 incoming)
{
    BsdfSample bsdf;
    bsdf.Direction = reflect(incoming, facing); // d - 2 (d . n) n
    bsdf.Weight = ReflectanceSpectrum(material, uv, wavelengths); // the deltas cancel and the 1 / cos cancels the cos
    bsdf.Pdf = 1.0f; // the one direction is always the one picked
    bsdf.SingleLane = false;
    return bsdf;
}

/**
 * <summary>
 * Whether a glass absorbs light along the way, coloring it by thickness.
 * </summary>
 * <param name="material">The material.</param>
 * <returns>True for glass with an absorption distance.</returns>
 */
bool IsAbsorbing(GpuMaterial material)
{
    return material.Type == MATERIALTYPE_GLASS && material.SurfaceParams.w > 0.0f;
}

/**
 * <summary>
 * How much light survives a distance inside absorbing glass, by Beer-Lambert.
 * </summary>
 * <param name="material">The glass.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="distance">How far the light traveled inside.</param>
 * <returns>The transmittance per lane.</returns>
 */
SampledSpectrum GlassTransmittance(GpuMaterial material, float2 uv, SampledWavelengths wavelengths, float distance)
{
    // the albedo is what survives AbsorptionDistance so T(t) = albedo^(t / d)
    return pow(max(ReflectanceSpectrum(material, uv, wavelengths), 1e-6f), distance / material.SurfaceParams.w);
}

/**
 * <summary>
 * The share of light a smooth dielectric reflects, the average of its two polarizations.
 * </summary>
 * <param name="cosIn">The cosine between the incoming ray and the facing normal.</param>
 * <param name="eta">The ratio n1 / n2 of the index the ray leaves over the one it enters.</param>
 * <returns>The reflectance, 1 past the critical angle.</returns>
 */
float FresnelDielectric(float cosIn, float eta)
{
    float sin2Out = eta * eta * (1.0f - cosIn * cosIn); // Snell squared
    float cosOut = sqrt(max(0.0f, 1.0f - sin2Out));

    // the s and p polarizations reflect differently and unpolarized light is their average
    float s = (eta * cosIn - cosOut) / (eta * cosIn + cosOut);
    float p = (cosIn - eta * cosOut) / (cosIn + eta * cosOut);


    return sin2Out >= 1.0f ? 1.0f : 0.5f * (s * s + p * p);
}

/**
 * <summary>
 * Each lane's Fresnel reflectance at dispersive glass, with its own index.
 * </summary>
 * <param name="iors">Each lane's index of refraction.</param>
 * <param name="entering">Whether the ray arrived from outside the glass.</param>
 * <param name="cosIn">The cosine between the incoming ray and the facing normal.</param>
 * <returns>The reflectance per lane.</returns>
 */
SampledSpectrum LaneReflectances(SampledSpectrum iors, bool entering, float cosIn)
{
    SampledSpectrum reflectances;
    [unroll]
    for (uint lane = 0u; lane < 4u; lane++)
        reflectances[lane] = FresnelDielectric(cosIn, entering ? 1.0f / iors[lane] : iors[lane]);


    return reflectances;
}

/**
 * <summary>
 * Whether a material is glass, the only thing that slows a pulse down.
 * </summary>
 * <param name="material">The material.</param>
 * <returns>True for glass.</returns>
 */
bool IsGlass(GpuMaterial material)
{
    return material.Type == MATERIALTYPE_GLASS;
}

/**
 * <summary>
 * Each lane's index of refraction in glass, read from its table when it disperses.
 * </summary>
 * <param name="material">The glass's material.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>Each lane's index.</returns>
 */
SampledSpectrum GlassIndices(GpuMaterial material, SampledWavelengths wavelengths)
{
    SampledSpectrum iors = material.SurfaceParams.xxxx; // rgb and clear glass bend every lane like n_d
#ifdef SPECTRAL
    if (material.SurfaceParams.y >= 0.0f)
        iors = TabulatedSpectrum((uint)material.SurfaceParams.y, wavelengths.Lambda);
#endif


    return iors;
}

static const float GROUP_INDEX_STEP = 2.5f; // nm on each side of a wavelength for the index's slope, half the table's spacing

/**
 * <summary>
 * The group index n - lambda dn/dlambda of glass, which sets how fast a pulse crosses it, per lane.
 * </summary>
 * <param name="glass">The glass's material.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>Each lane's group index.</returns>
 */
SampledSpectrum GroupIndex(GpuMaterial glass, SampledWavelengths wavelengths)
{
    SampledSpectrum index = glass.SurfaceParams.xxxx; // glass that doesn't disperse has n_g = n
#ifdef SPECTRAL
    if (glass.SurfaceParams.y >= 0.0f)
    {
        uint table = (uint)glass.SurfaceParams.y;
        float4 lambda = wavelengths.Lambda;
        SampledSpectrum slope = (TabulatedSpectrum(table, lambda + GROUP_INDEX_STEP) - TabulatedSpectrum(table, lambda - GROUP_INDEX_STEP)) / (2.0f * GROUP_INDEX_STEP);
        index = TabulatedSpectrum(table, lambda) - lambda * slope;
    }
#endif


    return index;
}

/**
 * <summary>
 * Reflects or refracts the ray at glass, each with the share of light the Fresnel equations give it.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="entering">Whether the ray arrived from outside the glass.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="incoming">The direction the ray arrived along.</param>
 * <param name="u">A uniform random number in the range [0, 1) that picks the branch.</param>
 * <param name="importance">Whether the path carries light from a lamp instead of gathering it for the camera.</param>
 * <returns>The reflected or refracted direction, its weight and the chance of its branch.</returns>
 */
BsdfSample SampleGlass(GpuMaterial material, float2 uv, float3 facing, bool entering, SampledWavelengths wavelengths, float3 incoming, float u, bool importance)
{
    bool dispersive = material.SurfaceParams.y >= 0.0f;
    // a dispersive glass reads each lane's own index from its table
    SampledSpectrum iors = GlassIndices(material, wavelengths);
    float ior = iors.x; // the hero's index decides where the path goes
    float eta = entering ? 1.0f / ior : ior; // n1 / n2 with air outside
    float cosIn = -dot(incoming, facing);
    float reflectance = FresnelDielectric(cosIn, eta);
    float3 refracted = refract(incoming, facing, eta);

    // reflect with the chance the surface reflects so each branch's weight is its share over its chance
    bool reflects = u < reflectance || dot(refracted, refracted) == 0.0f;

    BsdfSample bsdf;
    bsdf.Direction = reflects ? reflect(incoming, facing) : refracted;
    SampledSpectrum tint = IsAbsorbing(material) ? (SampledSpectrum)1.0f : ReflectanceSpectrum(material, uv, wavelengths); // absorbing glass colors by distance instead
    bsdf.Weight = tint * (reflects || importance ? 1.0f : eta * eta); // F / F, or (1 - F) eta^2 / (1 - F)
    bsdf.Pdf = reflects ? reflectance : 1.0f - reflectance; // the chance of the branch taken
    bsdf.SingleLane = false;

#ifdef SPECTRAL
    // only dispersive glass sends different wavelengths different ways
    if (dispersive)
    {
        if (reflects)
            bsdf.Weight *= LaneReflectances(iors, entering, cosIn) / reflectance; // each lane's F_i over the hero's F0
        else
            bsdf.SingleLane = true; // the other wavelengths would leave in other directions
    }
#endif


    return bsdf;
}

/**
 * <summary>
 * The share of light a smooth metal reflects at one wavelength, from its complex index n + ik.
 * </summary>
 * <param name="cosIn">The cosine between the incoming ray and the facing normal.</param>
 * <param name="eta">The metal's index over the air's, as (n, k), the reverse of FresnelDielectric's ratio.</param>
 * <returns>The reflectance, the average of the s and p polarizations.</returns>
 */
float FresnelConductor(float cosIn, float2 eta)
{
    float2 sin2Out = ComplexDiv(float2(1.0f - cosIn * cosIn, 0.0f), ComplexMul(eta, eta)); // Snell with a complex index
    float2 cosOut = ComplexSqrt(float2(1.0f, 0.0f) - sin2Out);

    float2 etaCos = eta * cosIn;
    float2 s = ComplexDiv(etaCos - cosOut, etaCos + cosOut);
    float2 p = ComplexDiv(float2(cosIn, 0.0f) - ComplexMul(eta, cosOut), float2(cosIn, 0.0f) + ComplexMul(eta, cosOut));


    return 0.5f * (dot(s, s) + dot(p, p)); // |r|^2 is the squared length of the complex number
}

/**
 * <summary>
 * Reflects the ray off a smooth metal, each wavelength weighted by its own Fresnel reflectance.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="incoming">The direction the ray arrived along.</param>
 * <returns>The reflected direction, its weight and its pdf.</returns>
 */
BsdfSample SampleMetal(GpuMaterial material, float3 facing, SampledWavelengths wavelengths, float3 incoming)
{
    float cosIn = -dot(incoming, facing);

#ifdef SPECTRAL
    // each lane reads its own n and k so every wavelength gets its own reflectance
    SampledSpectrum n = TabulatedSpectrum((uint)material.SurfaceParams.x, wavelengths.Lambda);
    SampledSpectrum k = TabulatedSpectrum((uint)material.SurfaceParams.y, wavelengths.Lambda);
    SampledSpectrum reflectance = float4(FresnelConductor(cosIn, float2(n.x, k.x)), FresnelConductor(cosIn, float2(n.y, k.y)),
                                         FresnelConductor(cosIn, float2(n.z, k.z)), FresnelConductor(cosIn, float2(n.w, k.w)));
#else
    // schlick's trick, the head-on color rising to white at grazing
    float3 headOn = material.Albedo;
    SampledSpectrum reflectance = float4(headOn + (1.0f - headOn) * pow(1.0f - cosIn, 5.0f), 0.0f);
#endif

    BsdfSample bsdf;
    bsdf.Direction = reflect(incoming, facing);
    bsdf.Weight = reflectance; // always reflects and the rest is absorbed
    bsdf.Pdf = 1.0f; // the one direction is always the one picked
    bsdf.SingleLane = false;
    return bsdf;
}

static const float FILM_SWIRL_SCALE = 3.0f; // swirl cells across a unit of the sphere's radius

/**
 * <summary>
 * The direction from a sphere's center that its longitude and latitude texture coordinates came from.
 * </summary>
 * <param name="uv">The sphere's texture coordinates.</param>
 * <returns>The unit direction in the sphere's local space.</returns>
 */
float3 SphereDirection(float2 uv)
{
    // the inverse of ObjectUv's sphere mapping
    float longitude = (uv.x - 0.5f) * 2.0f * PI;
    float latitude = (uv.y - 0.5f) * PI;


    return float3(sin(longitude) * cos(latitude), sin(latitude), -cos(longitude) * cos(latitude));
}

/**
 * <summary>
 * A smooth swirling pattern in space, from sine waves bent by each other.
 * </summary>
 * <param name="p">The point to evaluate at.</param>
 * <returns>A value from -1 to 1.</returns>
 */
float SwirlNoise(float3 p)
{
    // each round of warping turns straight waves further into eddies
    p += 0.6f * sin(p.yzx * 1.7f + float3(0.0f, 2.1f, 4.2f));
    p += 0.4f * sin(p.zxy * 2.3f + float3(1.3f, 3.7f, 0.5f));


    return sin(p.x) * sin(p.y) * sin(p.z);
}

/**
 * <summary>
 * How thick a soap film is at a point, thinnest at the top where it has drained.
 * </summary>
 * <param name="material">The film's material.</param>
 * <param name="uv">Where on the sphere the point is, which carries the swirl as the sphere turns.</param>
 * <param name="outward">The film's outward normal in world space.</param>
 * <returns>The thickness in nanometers.</returns>
 */
float FilmThickness(GpuMaterial material, float2 uv, float3 outward)
{
    float drained = 0.5f * (1.0f - outward.y); // 0 at the top and 1 at the bottom
    float swirl = SwirlNoise(SphereDirection(uv) * FILM_SWIRL_SCALE);


    return max(0.0f, material.SurfaceParams.y + material.SurfaceParams.z * drained + material.SurfaceParams.w * swirl);
}

/**
 * <summary>
 * Airy's reflectance of a film with the same medium on both sides, for one polarization.
 * </summary>
 * <param name="r2">The squared Fresnel amplitude at one face.</param>
 * <param name="phase">The phase the wave inside gains on one round trip.</param>
 * <returns>The share of light the film reflects.</returns>
 */
float AiryReflectance(float r2, float phase)
{
    // the back face reflects with the opposite sign so the faces cancel at zero thickness
    float c = cos(phase);


    return 2.0f * r2 * (1.0f - c) / (1.0f - 2.0f * r2 * c + r2 * r2);
}

/**
 * <summary>
 * The share of light a soap film reflects at one wavelength, from the interference of every bounce inside it.
 * </summary>
 * <param name="cosIn">The cosine between the incoming ray and the facing normal.</param>
 * <param name="index">The film's index of refraction.</param>
 * <param name="thickness">The film's thickness in nanometers.</param>
 * <param name="lambda">The wavelength in nanometers.</param>
 * <returns>The reflectance, the average of the s and p polarizations.</returns>
 */
float FilmReflectance(float cosIn, float index, float thickness, float lambda)
{
    float cosOut = sqrt(1.0f - (1.0f - cosIn * cosIn) / (index * index)); // light always gets into a denser film
    float rs = (cosIn - index * cosOut) / (cosIn + index * cosOut);
    float rp = (index * cosIn - cosOut) / (index * cosIn + cosOut);
    float phase = 4.0f * PI * index * thickness * cosOut / lambda; // the path 2 n d cos over the wavelength, in radians


    return 0.5f * (AiryReflectance(rs * rs, phase) + AiryReflectance(rp * rp, phase));
}

/**
 * <summary>
 * Reflects off a soap film or passes straight through it, each wavelength weighted by its own interference.
 * </summary>
 * <param name="material">The film's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="frontFace">Whether the ray hit the outside of the surface.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="incoming">The direction the ray arrived along.</param>
 * <param name="u">A uniform random number in the range [0, 1) that picks the branch.</param>
 * <returns>The reflected or straight-through direction, its weight and the chance of its branch.</returns>
 */
BsdfSample SampleThinFilm(GpuMaterial material, float2 uv, float3 facing, bool frontFace, SampledWavelengths wavelengths, float3 incoming, float u)
{
    float4 lambda = LaneWavelengths(wavelengths);
    float cosIn = -dot(incoming, facing);
    float thickness = FilmThickness(material, uv, frontFace ? facing : -facing);
    float index = material.SurfaceParams.x;
    SampledSpectrum reflectance = float4(FilmReflectance(cosIn, index, thickness, lambda.x), FilmReflectance(cosIn, index, thickness, lambda.y),
                                         FilmReflectance(cosIn, index, thickness, lambda.z), FilmReflectance(cosIn, index, thickness, lambda.w));

    // every lane leaves the same way so the branch is picked by the lanes' mean and each lane weighted by its own share
#ifdef SPECTRAL
    float chance = dot(reflectance, 0.25f);
#else
    float chance = dot(reflectance.xyz, 1.0f / 3.0f);
#endif
    bool reflects = u < chance;

    BsdfSample bsdf;
    bsdf.Direction = reflects ? reflect(incoming, facing) : incoming; // air on both sides so nothing bends
    bsdf.Weight = reflects ? reflectance / chance : (1.0f - reflectance) / (1.0f - chance);
    bsdf.Pdf = reflects ? chance : 1.0f - chance;
    bsdf.SingleLane = false;


    return bsdf;
}

static const uint GRATING_ORDERS = 5u; // orders 0, +1, -1, +2 and -2

/**
 * <summary>
 * Whether a material is a grating, which needs to know which way its grooves run.
 * </summary>
 * <param name="material">The material.</param>
 * <returns>True for a grating.</returns>
 */
bool HasGrooves(GpuMaterial material)
{
    return material.Type == MATERIALTYPE_GRATING;
}

/**
 * <summary>
 * The direction across a grating's grooves at a point, in the surface's plane.
 * </summary>
 * <param name="material">The grating's material.</param>
 * <param name="obj">The object the grating is on.</param>
 * <param name="position">The point in world space.</param>
 * <param name="normal">The surface normal there.</param>
 * <returns>The unit direction across the grooves, or zero where it has none.</returns>
 */
float3 GrooveAcross(GpuMaterial material, GpuObject obj, float3 position, float3 normal)
{
    bool circular = material.SurfaceParams.y > 0.0f; // grooves circle the object origin like a cd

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
 * Picks a diffraction order by the share of light each one gets.
 * </summary>
 * <param name="material">The grating's material.</param>
 * <param name="u">A uniform random number in the range [0, 1).</param>
 * <param name="chance">The chance of the order picked.</param>
 * <returns>The order, from -2 to 2.</returns>
 */
int PickOrder(GpuMaterial material, float u, out float chance)
{
    float first = material.SurfaceParams.z;
    float second = material.SurfaceParams.w;
    float shares[GRATING_ORDERS] = { 1.0f - 2.0f * (first + second), first, first, second, second };
    int orders[GRATING_ORDERS] = { 0, 1, -1, 2, -2 };

    // walk the shares until they pass u, the last order catching rounding
    int order = -2;
    chance = second;
    float total = 0.0f;
    bool found = false;
    [unroll]
    for (uint i = 0u; i < GRATING_ORDERS; i++)
    {
        total += shares[i];
        if (!found && u < total)
        {
            order = orders[i];
            chance = shares[i];
            found = true;
        }
    }


    return order;
}

/**
 * <summary>
 * Reflects off a diffraction grating into one order, turned across the grooves by the order times the wavelength over the spacing.
 * </summary>
 * <param name="material">The grating's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="across">The direction across the grooves in the surface.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="incoming">The direction the ray arrived along.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1), the order and in RGB mode the channel.</param>
 * <returns>The order's direction, its weight and the chance of the order.</returns>
 */
BsdfSample SampleGrating(GpuMaterial material, float2 uv, float3 facing, float3 across, SampledWavelengths wavelengths, float3 incoming, float2 u)
{
    float chance;
    int order = PickOrder(material, u.x, chance);
    SampledSpectrum tint = ReflectanceSpectrum(material, uv, wavelengths);

#ifdef SPECTRAL
    float lambda = wavelengths.Lambda.x; // the hero's wavelength decides the angle
    SampledSpectrum lanes = (SampledSpectrum)1.0f;
#else
    // RGB has three wavelengths so an order sends one channel at a time
    uint channel = min((uint)(u.y * 3.0f), 2u);
    float lambda = RGB_WAVELENGTHS[channel];
    SampledSpectrum lanes = order == 0 ? (SampledSpectrum)1.0f : 3.0f * float4(channel == 0u, channel == 1u, channel == 2u, 0.0f);
#endif

    // the grating equation keeps the travel along the grooves and shifts the travel across them
    float3 along = incoming - facing * dot(incoming, facing);
    along += (float)order * lambda / material.SurfaceParams.x * across;
    float leftover = 1.0f - dot(along, along);
    bool exists = leftover > 0.0f; // past grazing an order can't leave the surface

    BsdfSample bsdf;
    bsdf.Direction = along + facing * sqrt(max(leftover, 0.0f));
    bsdf.Weight = exists ? tint * lanes : (SampledSpectrum)0.0f; // each order's share over its chance is 1
    bsdf.Pdf = chance;
#ifdef SPECTRAL
    bsdf.SingleLane = order != 0; // other wavelengths would leave at other angles
#else
    bsdf.SingleLane = false;
#endif


    return bsdf;
}

/**
 * <summary>
 * Samples the direction a path bounces in.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="frontFace">Whether the ray hit the outside of the surface.</param>
 * <param name="incoming">The direction the ray arrived along.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="u">A 2D uniform random sample in the range [0, 1).</param>
 * <param name="importance">Whether the path carries light from a lamp instead of gathering it for the camera.</param>
 * <param name="across">The direction across a grating's grooves, zero on other materials.</param>
 * <returns>The bounce direction, its weight and its pdf.</returns>
 */
BsdfSample SampleBsdf(GpuMaterial material, float2 uv, float3 facing, bool frontFace, float3 incoming, SampledWavelengths wavelengths, float2 u, bool importance, float3 across)
{
    BsdfSample bsdf;
    if (material.Type == MATERIALTYPE_GLASS)
        bsdf = SampleGlass(material, uv, facing, frontFace, wavelengths, incoming, u.x, importance);
    else if (material.Type == MATERIALTYPE_METAL)
        bsdf = SampleMetal(material, facing, wavelengths, incoming);
    else if (material.Type == MATERIALTYPE_MIRROR)
        bsdf = SampleMirror(material, uv, facing, wavelengths, incoming);
    else if (material.Type == MATERIALTYPE_THIN_FILM)
        bsdf = SampleThinFilm(material, uv, facing, frontFace, wavelengths, incoming, u.x);
    else if (material.Type == MATERIALTYPE_GRATING)
        bsdf = SampleGrating(material, uv, facing, across, wavelengths, incoming, u);
    else
        bsdf = SampleLambert(material, uv, facing, wavelengths, u);

    return bsdf;
}

/**
 * <summary>
 * Evaluates the BSDF for a pair of directions.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="uv">Where on the material's texture the surface was hit.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <param name="direction">The direction light leaves toward.</param>
 * <returns>The BSDF value f, without the cosine.</returns>
 */
SampledSpectrum EvalBsdf(GpuMaterial material, float2 uv, float3 facing, SampledWavelengths wavelengths, float3 direction)
{
    SampledSpectrum f = (SampledSpectrum)0;

    // no sampled direction lands exactly on a delta
    if (!IsDelta(material))
    {
        // light from below the surface never reaches the front
        f = dot(facing, direction) > 0.0f ? ReflectanceSpectrum(material, uv, wavelengths) / PI : (SampledSpectrum)0;
    }


    return f;
}

/**
 * <summary>
 * Computes the pdf SampleBsdf has of picking a direction.
 * </summary>
 * <param name="material">The surface's material.</param>
 * <param name="facing">The normal on the side the ray arrived from.</param>
 * <param name="direction">The sampled direction.</param>
 * <returns>The solid angle pdf.</returns>
 */
float PdfBsdf(GpuMaterial material, float3 facing, float3 direction)
{
    // no sampled direction lands exactly on a delta
    return IsDelta(material) ? 0.0f : CosineHemispherePdf(max(0.0f, dot(facing, direction)));
}

#endif
