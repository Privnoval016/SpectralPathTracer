/**
 * <summary>
 * A linear sRGB color turned into a spectrum by the method the Upsampling setting picks.
 * </summary>
 */

#ifndef SPT_RGB_SPECTRUM_INCLUDED
#define SPT_RGB_SPECTRUM_INCLUDED

#include "../GpuData.hlsl"
#include "SampledSpectrum.hlsl"
#include "SigmoidSpectrum.hlsl"
#include "SmitsTables.hlsl"

static const float BOX_BLUE_GREEN_EDGE = 490.0f; // nm, as in Upsampling.cs
static const float BOX_GREEN_RED_EDGE = 580.0f; // nm

/**
 * <summary>
 * Smits' reflectance spectrum for a color at one wavelength, the white basis plus the two its channels need.
 * </summary>
 * <param name="rgb">The linear sRGB color.</param>
 * <param name="lambda">The wavelength in nm.</param>
 * <returns>The reflectance.</returns>
 */
float SmitsAt(float3 rgb, float lambda)
{
    float position = clamp((lambda - SMITS_FIRST_WAVELENGTH) / (SMITS_LAST_WAVELENGTH - SMITS_FIRST_WAVELENGTH) * (SMITS_COUNT - 1u), 0.0f, SMITS_COUNT - 1u);
    uint row = min((uint)position, SMITS_COUNT - 2u);
    float4 wcmy = lerp(SMITS_WCMY[row], SMITS_WCMY[row + 1u], position - row); // white, cyan, magenta, yellow
    float3 primaries = lerp(SMITS_RGB[row], SMITS_RGB[row + 1u], position - row); // red, green, blue

    // the smallest channel is the white everyone shares, the middle one the secondary color, the rest the primary
    float value;
    if (rgb.r <= rgb.g && rgb.r <= rgb.b)
        value = rgb.r * wcmy.x + (rgb.g <= rgb.b ? (rgb.g - rgb.r) * wcmy.y + (rgb.b - rgb.g) * primaries.z : (rgb.b - rgb.r) * wcmy.y + (rgb.g - rgb.b) * primaries.y);
    else if (rgb.g <= rgb.r && rgb.g <= rgb.b)
        value = rgb.g * wcmy.x + (rgb.r <= rgb.b ? (rgb.r - rgb.g) * wcmy.z + (rgb.b - rgb.r) * primaries.z : (rgb.b - rgb.g) * wcmy.z + (rgb.r - rgb.b) * primaries.x);
    else
        value = rgb.b * wcmy.x + (rgb.r <= rgb.g ? (rgb.r - rgb.b) * wcmy.w + (rgb.g - rgb.r) * primaries.y : (rgb.g - rgb.b) * wcmy.w + (rgb.r - rgb.g) * primaries.x);


    return max(0.0f, value * SMITS_REFLECTANCE_SCALE);
}

/**
 * <summary>
 * A box spectrum for a color at one wavelength, each channel a flat block over its third of the range.
 * </summary>
 * <param name="rgb">The linear sRGB color.</param>
 * <param name="lambda">The wavelength in nm.</param>
 * <returns>The value of the channel's block the wavelength falls in.</returns>
 */
float BoxAt(float3 rgb, float lambda)
{
    // a color outside sRGB has a negative channel which no surface can reflect
    return max(0.0f, lambda < BOX_BLUE_GREEN_EDGE ? rgb.b : lambda < BOX_GREEN_RED_EDGE ? rgb.g : rgb.r);
}

/**
 * <summary>
 * A color's spectrum at each lane's wavelength, by the method the Upsampling setting picks.
 * </summary>
 * <param name="rgb">The linear sRGB color.</param>
 * <param name="sigmoid">The color's sigmoid coefficients with the scale in w.</param>
 * <param name="lambda">One wavelength per lane, in nm.</param>
 * <returns>The spectrum per lane.</returns>
 */
SampledSpectrum UpsampledSpectrum(float3 rgb, float4 sigmoid, float4 lambda)
{
    SampledSpectrum spectrum;
    if (_Upsampling == UPSAMPLING_SMITS)
        spectrum = float4(SmitsAt(rgb, lambda.x), SmitsAt(rgb, lambda.y), SmitsAt(rgb, lambda.z), SmitsAt(rgb, lambda.w));
    else if (_Upsampling == UPSAMPLING_BOX)
        spectrum = float4(BoxAt(rgb, lambda.x), BoxAt(rgb, lambda.y), BoxAt(rgb, lambda.z), BoxAt(rgb, lambda.w));
    else
        spectrum = EvaluateSigmoid(sigmoid, lambda);


    return spectrum;
}

#endif
