//
// This file was automatically generated. Please don't edit by hand. Execute Editor command [ Edit > Rendering > Generate Shader Includes ] instead
//

#ifndef GPUSPLATRAY_CS_HLSL
#define GPUSPLATRAY_CS_HLSL
// Generated from SpectralPathTracer.GpuSplatRay
// PackingRules = Exact
struct GpuSplatRay
{
    float3 Origin;
    float MaxDistance;
    float3 Direction;
    uint PixelIndex;
    float3 Color;
    uint Depth;
};


#endif
