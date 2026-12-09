using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Where a fog volume's fog lives relative to glass.
     * </summary>
     */
    [GenerateHLSL]
    public enum VolumePlacement
    {
        OutsideGlass = 0, // haze around glass but never inside it
        InsideGlass = 1, // milky water or a cloudy gem, only inside glass
        Anywhere = 2 // both
    }
}
