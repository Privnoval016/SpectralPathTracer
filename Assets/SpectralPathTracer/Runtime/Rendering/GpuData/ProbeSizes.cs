using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Sizes of the path inspector's records, shared with the kernels that write them.
     * </summary>
     */
    [GenerateHLSL]
    public enum ProbeSizes
    {
        Paths = 16, // the last samples kept, one path each
        Vertices = PathTracerSettings.MaxBounceLimit + 1, // the camera ray's hit and every bounce
        SpectrumStart = Cie.FirstWavelength, // nm where the first bin starts
        BinWidth = 5, // nm per spectrum bin
        SpectrumBins = (Cie.LastWavelength - Cie.FirstWavelength) / BinWidth // 94 bins up to 830 nm
    }
}
