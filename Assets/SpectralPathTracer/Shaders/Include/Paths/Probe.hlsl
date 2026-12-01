/**
 * <summary>
 * Records the paths of the pixel the path inspector is probing.
 * </summary>
 */

#ifndef SPT_PROBE_INCLUDED
#define SPT_PROBE_INCLUDED

#include "../GpuData.hlsl"
#include "../Spectrum/SampledSpectrum.hlsl"

RWStructuredBuffer<GpuProbePath> _ProbePaths;
RWStructuredBuffer<GpuProbeVertex> _ProbeVertices;
RWStructuredBuffer<float> _ProbeSpectrum; // one value per bin, then the sample count

/**
 * <summary>
 * Whether a path belongs to the probed pixel.
 * </summary>
 * <param name="path">The path.</param>
 * <returns>True when the inspector records it.</returns>
 */
bool IsProbed(GpuPathState path)
{
    return path.PixelIndex == _ProbePixel;
}

/**
 * <summary>
 * Where a probed path keeps its record, cycling through the last few samples.
 * </summary>
 * <param name="path">The probed path.</param>
 * <returns>The path's slot.</returns>
 */
uint ProbeSlot(GpuPathState path)
{
    return path.SampleIndex % PROBESIZES_PATHS;
}

/**
 * <summary>
 * Where a probed path's vertex at one depth is kept.
 * </summary>
 * <param name="path">The probed path.</param>
 * <param name="depth">The vertex's depth.</param>
 * <returns>The vertex's index.</returns>
 */
uint ProbeVertexIndex(GpuPathState path, uint depth)
{
    return ProbeSlot(path) * PROBESIZES_VERTICES + depth;
}

/**
 * <summary>
 * Starts a probed path's record and clears the vertices an older sample left in its slot.
 * </summary>
 * <param name="path">The probed path.</param>
 * <param name="origin">Where its camera ray starts.</param>
 */
void StartProbe(GpuPathState path, float3 origin)
{
    GpuProbePath probe = (GpuProbePath)0;
    probe.Wavelengths = path.Wavelengths;
    probe.Origin = origin;
    probe.PixelIndex = path.PixelIndex;
    probe.SampleIndex = path.SampleIndex;
    probe.Filled = 1u;
#ifdef SPECTRAL
    probe.Spectral = 1u;
#endif
    _ProbePaths[ProbeSlot(path)] = probe;

    // a shorter path would otherwise inherit the older sample's deeper vertices
    for (uint depth = 0u; depth < PROBESIZES_VERTICES; depth++)
        _ProbeVertices[ProbeVertexIndex(path, depth)] = (GpuProbeVertex)0;
}

/**
 * <summary>
 * Records where a probed path arrived and what it found there.
 * </summary>
 * <param name="path">The probed path, before this vertex changes its throughput.</param>
 * <param name="depth">The vertex's depth.</param>
 * <param name="position">The hit, or a point along an escaping ray.</param>
 * <param name="probeEvent">What happened there, a ProbeEvent.</param>
 */
void ProbeVertex(GpuPathState path, uint depth, float3 position, uint probeEvent)
{
    GpuProbeVertex vertex = (GpuProbeVertex)0;
    vertex.Position = position;
    vertex.Event = probeEvent;
    vertex.Throughput = path.Throughput;
    _ProbeVertices[ProbeVertexIndex(path, depth)] = vertex;
}

/**
 * <summary>
 * What a probed surface hit counts as, given whether it emits and whether its light was skipped.
 * </summary>
 * <param name="emits">Whether the surface gives off light toward the path.</param>
 * <param name="skipped">Whether the last shadow ray already counted that light.</param>
 * <returns>The ProbeEvent for the hit.</returns>
 */
uint ProbeSurfaceEvent(bool emits, bool skipped)
{
    uint lightEvent = skipped ? PROBEEVENT_SKIPPED_LIGHT : PROBEEVENT_LIGHT;
    return emits ? lightEvent : PROBEEVENT_BOUNCE;
}

/**
 * <summary>
 * Records the shadow ray a probed vertex sends.
 * </summary>
 * <param name="path">The probed path.</param>
 * <param name="depth">The vertex's depth.</param>
 * <param name="shadow">The shadow ray.</param>
 * <returns>The vertex's index plus 1, for the Shadow kernel to report back to.</returns>
 */
uint ProbeShadowRay(GpuPathState path, uint depth, GpuShadowRay shadow)
{
    uint index = ProbeVertexIndex(path, depth);
    _ProbeVertices[index].ShadowTarget = shadow.Origin + shadow.Direction * shadow.MaxDistance;
    _ProbeVertices[index].Shadow = PROBESHADOW_SENT;


    return index + 1u;
}

/**
 * <summary>
 * Finishes a probed path's record and adds its lanes to the pixel's spectrum.
 * </summary>
 * <param name="path">The probed path after its last bounce.</param>
 * <param name="radiance">Its radiance with ended lanes made up for.</param>
 * <param name="wavelengths">Its wavelengths.</param>
 */
void FinishProbe(GpuPathState path, SampledSpectrum radiance, SampledWavelengths wavelengths)
{
    _ProbePaths[ProbeSlot(path)].Radiance = radiance;

#ifdef SPECTRAL
    // a locked wavelength or an aov has no spectrum to estimate
    if (_LockedWavelength > 0.0f || _Aov != AOV_NONE)
        return;

    // the first sample after a reset starts the spectrum over
    if (path.SampleIndex == 0u)
    {
        for (uint bin = 0u; bin <= PROBESIZES_SPECTRUM_BINS; bin++)
            _ProbeSpectrum[bin] = 0.0f;
    }

    // each lane estimates its bin's integral as L / p and the four lanes share the sample
    for (uint lane = 0u; lane < 4u; lane++)
    {
        int bin = (int)floor((wavelengths.Lambda[lane] - PROBESIZES_SPECTRUM_START) / PROBESIZES_BIN_WIDTH);
        if (bin >= 0 && bin < PROBESIZES_SPECTRUM_BINS && wavelengths.Pdf[lane] > 0.0f)
            _ProbeSpectrum[bin] += 0.25f * radiance[lane] / wavelengths.Pdf[lane];
    }

    _ProbeSpectrum[PROBESIZES_SPECTRUM_BINS] += 1.0f;
#endif
}

#endif
