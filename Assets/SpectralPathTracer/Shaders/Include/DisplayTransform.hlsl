/**
 * <summary>
 * Bringing linear sRGB light into the screen's gamut and range.
 * </summary>
 */

#ifndef SPT_DISPLAY_TRANSFORM_INCLUDED
#define SPT_DISPLAY_TRANSFORM_INCLUDED

static const float3 SRGB_LUMINANCE = float3(0.2126f, 0.7152f, 0.0722f); // linear sRGB's row of Y

// the published AgX matrices with their columns as rows so mul(color, matrix) applies them
static const float3x3 AGX_INSET = float3x3(
    0.842479062253094f, 0.0423282422610123f, 0.0423756549057051f,
    0.0784335999999992f, 0.878468636469772f, 0.0784336f,
    0.0792237451477643f, 0.0791661274605434f, 0.879142973793104f);
static const float3x3 AGX_OUTSET = float3x3(
    1.19687900512017f, -0.0528968517574562f, -0.0529716355144438f,
    -0.0980208811401368f, 1.15190312990417f, -0.0980434501171241f,
    -0.0990297440797205f, -0.0989611768448433f, 1.15107367264116f);

static const float AGX_MIN_EV = -12.47393f; // log2 of the darkest light the curve resolves, 10 stops under middle gray
static const float AGX_MAX_EV = 4.026069f; // log2 of the brightest, 6.5 stops over it

/**
 * <summary>
 * Mixes an out-of-gamut color with gray of the same luminance until no channel is negative.
 * </summary>
 * <param name="color">The linear sRGB color.</param>
 * <returns>The color with its luminance and hue kept and its lowest channel at 0, or unchanged if it was in gamut.</returns>
 */
float3 DesaturateIntoGamut(float3 color)
{
    float luminance = max(dot(color, SRGB_LUMINANCE), 0.0f);
    float lowest = min(color.r, min(color.g, color.b));

    // a fraction t toward gray lifts channel c to 0 at t = c / (c - Y)
    float t = lowest < 0.0f ? lowest / (lowest - luminance) : 0.0f;


    return lerp(color, luminance.xxx, t);
}

/**
 * <summary>
 * The polynomial fit of AgX's contrast curve.
 * </summary>
 * <param name="x">The log encoded light from 0 to 1.</param>
 * <returns>The display value from 0 to 1.</returns>
 */
float3 AgXContrast(float3 x)
{
    float3 x2 = x * x;
    float3 x4 = x2 * x2;


    return 15.5f * x4 * x2 - 40.14f * x4 * x + 31.96f * x4 - 6.868f * x2 * x + 0.4298f * x2 + 0.1191f * x - 0.00232f;
}

/**
 * <summary>
 * Tone maps linear light with AgX, fading bright colors toward white the way film does.
 * </summary>
 * <param name="color">The linear sRGB color, never negative.</param>
 * <returns>Linear sRGB from 0 to 1.</returns>
 */
float3 AgX(float3 color)
{
    // log2 spaces exposure stops evenly between the curve's black and white
    float3 encoded = clamp(log2(max(mul(color, AGX_INSET), 1e-10f)), AGX_MIN_EV, AGX_MAX_EV);
    encoded = (encoded - AGX_MIN_EV) / (AGX_MAX_EV - AGX_MIN_EV);

    float3 display = mul(AgXContrast(encoded), AGX_OUTSET);


    return pow(max(display, 0.0f), 2.2f); // linear again since the blit encodes sRGB
}

#endif
