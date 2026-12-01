/**
 * <summary>
 * Complex numbers as float2 (real, imaginary), for the Fresnel equations of metals.
 * </summary>
 */

#ifndef SPT_COMPLEX_INCLUDED
#define SPT_COMPLEX_INCLUDED

/**
 * <summary>
 * Multiplies two complex numbers.
 * </summary>
 * <param name="a">The first number.</param>
 * <param name="b">The second number.</param>
 * <returns>a b.</returns>
 */
float2 ComplexMul(float2 a, float2 b)
{
    return float2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x);
}

/**
 * <summary>
 * Divides two complex numbers.
 * </summary>
 * <param name="a">The numerator.</param>
 * <param name="b">The denominator.</param>
 * <returns>a / b.</returns>
 */
float2 ComplexDiv(float2 a, float2 b)
{
    return float2(a.x * b.x + a.y * b.y, a.y * b.x - a.x * b.y) / dot(b, b); // multiply by the conjugate over |b|^2
}

/**
 * <summary>
 * The principal square root of a complex number.
 * </summary>
 * <param name="z">The number.</param>
 * <returns>The root with a non-negative real part.</returns>
 */
float2 ComplexSqrt(float2 z)
{
    float magnitude = length(z);
    float real = sqrt(max(0.0f, 0.5f * (magnitude + z.x)));
    float imaginary = sqrt(max(0.0f, 0.5f * (magnitude - z.x)));


    return float2(real, z.y < 0.0f ? -imaginary : imaginary);
}

#endif
