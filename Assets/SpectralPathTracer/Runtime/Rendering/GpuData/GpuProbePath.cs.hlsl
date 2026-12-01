//
// This file was automatically generated. Please don't edit by hand. Execute Editor command [ Edit > Rendering > Generate Shader Includes ] instead
//

#ifndef GPUPROBEPATH_CS_HLSL
#define GPUPROBEPATH_CS_HLSL
// Generated from SpectralPathTracer.GpuProbePath
// PackingRules = Exact
struct GpuProbePath
{
    float4 Wavelengths;
    float4 Radiance;
    float3 Origin;
    uint PixelIndex;
    uint SampleIndex;
    uint Spectral;
    uint Filled;
    uint Padding1;
};


#endif
