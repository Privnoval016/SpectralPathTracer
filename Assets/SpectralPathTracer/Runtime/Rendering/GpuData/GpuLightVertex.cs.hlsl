//
// This file was automatically generated. Please don't edit by hand. Execute Editor command [ Edit > Rendering > Generate Shader Includes ] instead
//

#ifndef GPULIGHTVERTEX_CS_HLSL
#define GPULIGHTVERTEX_CS_HLSL
// Generated from SpectralPathTracer.GpuLightVertex
// PackingRules = Exact
struct GpuLightVertex
{
    float3 Position;
    int ObjectIndex;
    float3 Facing;
    uint Flags;
    float3 Incoming;
    uint Depth;
    float2 Uv;
    uint Lanes;
    uint Padding0;
    float4 Throughput;
    float4 MisVcm;
    float4 MisVc;
};


#endif
