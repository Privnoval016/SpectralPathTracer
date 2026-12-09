namespace SpectralPathTracer
{
    /**
     * <summary>
     * Which paths make the image, and how their estimates combine.
     * </summary>
     */
    public enum Strategy
    {
        PathTracing, // camera paths alone
        LightTracing, // light paths alone with camera paths only counting samples
        Sum, // both at full weight so light both can find counts twice
        Average, // both at half weight
        Mis // both weighted path by path with the balance heuristic
    }
}
