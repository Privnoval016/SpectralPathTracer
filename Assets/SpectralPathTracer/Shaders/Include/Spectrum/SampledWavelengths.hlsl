/**
 * <summary>
 * The four wavelengths a path carries and their pdfs, chosen once per sample.
 * </summary>
 */

#ifndef SPT_SAMPLED_WAVELENGTHS_INCLUDED
#define SPT_SAMPLED_WAVELENGTHS_INCLUDED

#include "../GpuData.hlsl"
#include "../Common.hlsl"
#include "../Sampling/Sampler.hlsl"
#include "Cie.hlsl"

StructuredBuffer<float> _WavelengthCdf; // the wavelength distribution's CDF, WAVELENGTH_BINS + 1 values from 0 to 1

static const uint WAVELENGTH_BINS = WAVELENGTHBINS_COUNT; // from the WavelengthBins enum so the CPU and the GPU can't disagree
static const float WAVELENGTH_BIN_WIDTH = 1.0f / WAVELENGTHBINS_PER_NM; // nm

struct SampledWavelengths
{
    float4 Lambda; // nm per lane
    float4 Pdf; // pdf per lane
};

/**
 * <summary>
 * Draws one wavelength from the scene's wavelength CDF.
 * this is like the same thing as the C# mirror
 * </summary>
 * <param name="u">A uniform random number in [0, 1).</param>
 * <param name="pdf">The density at the drawn wavelength, per nm.</param>
 * <returns>The wavelength in nm.</returns>
 */
float SampleWavelengthCdf(float u, out float pdf)
{
    uint low = 0u;
    uint high = WAVELENGTH_BINS;
    while (low < high)
    {
        uint middle = (low + high) / 2u;
        if (_WavelengthCdf[middle] <= u)
            low = middle + 1u;
        else
            high = middle;
    }

    uint bin = low - 1u; // cdf[0] = 0 <= u so low is at least 1
    float start = _WavelengthCdf[bin];
    float width = _WavelengthCdf[bin + 1u] - start;
    pdf = width / WAVELENGTH_BIN_WIDTH; // the bin's probability per nm


    return CIE_FIRST_WAVELENGTH + (bin + (u - start) / width) * WAVELENGTH_BIN_WIDTH;
}

/**
 * <summary>
 * Samples a set of wavelengths for a path.
 * </summary>
 * <param name="u">A uniform random number in [0, 1).</param>
 * <returns>The sampled wavelengths.</returns>
 */
SampledWavelengths SampleWavelengths(float u)
{
    SampledWavelengths wavelengths;

#ifdef SPECTRAL
    // the hero wavelength and three more a quarter of the distribution apart so each path covers the whole spectrum
    float4 lambda = 0.0f;
    float4 pdf = 1.0f; // stays 1 in lanes that never divide so they can't divide by zero
    [unroll]
    for (uint lane = 0u; lane < 4u; lane++)
        lambda[lane] = SampleWavelengthCdf(frac(u + 0.25f * lane), pdf[lane]); // rotated in the CDF so every lane keeps the scene's distribution

    // a locked wavelength replaces the draw in the hero lane, and the other lanes are masked off
    if (_LockedWavelength > 0.0f)
    {
        lambda = float4(_LockedWavelength, 0.0f, 0.0f, 0.0f);
        pdf = 1.0f;
    }

    wavelengths.Lambda = lambda;
    wavelengths.Pdf = pdf;
#else
    wavelengths.Lambda = 0.0f;
    wavelengths.Pdf = 1.0f;
#endif

    return wavelengths;
}

/**
 * <summary>
 * Draws a slot's four wavelengths from its pixel and sample.
 * </summary>
 * <param name="outputPixel">The pixel coordinates in the output buffer.</param>
 * <param name="sampleIndex">The path's sample index.</param>
 * <returns>The sampled wavelengths.</returns>
 */
SampledWavelengths DrawWavelengths(uint2 outputPixel, uint sampleIndex)
{
    // stratified draws spread each pixel's wavelengths evenly over its samples
    uint wavelengthDimension = BounceDimension(0u, SLOT_WAVELENGTH);
    float u = _StratifyWavelengths != 0u
        ? SampleStratified(outputPixel, sampleIndex, wavelengthDimension)
        : SampleUniform(outputPixel, sampleIndex, wavelengthDimension);


    return SampleWavelengths(u);
}

/**
 * <summary>
 * Loads the sampled wavelengths from the path state.
 * </summary>
 * <param name="path">The path state to load the wavelengths from.</param>
 * <returns>The sampled wavelengths.</returns>
 */
SampledWavelengths LoadWavelengths(GpuPathState path)
{
    SampledWavelengths wavelengths;
    wavelengths.Lambda = path.Wavelengths;
    wavelengths.Pdf = path.WavelengthPdfs;

    return wavelengths;
}

/**
 * <summary>
 * Stores the sampled wavelengths in the path state.
 * </summary>
 * <param name="path">The path state to store the wavelengths in.</param>
 * <param name="wavelengths">The sampled wavelengths to store.</param>
 */
void StoreWavelengths(inout GpuPathState path, SampledWavelengths wavelengths)
{
    path.Wavelengths = wavelengths.Lambda;
    path.WavelengthPdfs = wavelengths.Pdf;
}

/**
 * <summary>
 * The wavelength each lane stands for, which in RGB mode is where its channel sits.
 * </summary>
 * <param name="wavelengths">The path's wavelengths.</param>
 * <returns>Each lane's wavelength in nm.</returns>
 */
float4 LaneWavelengths(SampledWavelengths wavelengths)
{
#ifdef SPECTRAL
    return wavelengths.Lambda;
#else
    return RGB_WAVELENGTHS; // rgb pretends its three channels are three wavelengths
#endif
}

#endif
