using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * How Display rolls bright light off into the screen's range.
     * </summary>
     */
    [GenerateHLSL]
    public enum ToneMapping
    {
        None = 0, // exposure and a clamp
        AgX = 1 // a filmic curve that fades bright colors toward white
    }
}
