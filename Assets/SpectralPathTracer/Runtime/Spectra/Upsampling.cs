using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * How a linear sRGB color becomes a spectrum in spectral mode.
     * </summary>
     */
    [GenerateHLSL]
    public enum Upsampling
    {
        Sigmoid = 0, // Jakob and Hanika's fitted sigmoid, exact under D65
        Smits = 1, // Smits' sums of seven basis spectra
        Box = 2 // one flat block per channel
    }
}