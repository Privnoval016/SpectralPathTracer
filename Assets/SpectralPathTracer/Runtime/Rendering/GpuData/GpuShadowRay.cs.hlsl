//
// This file was automatically generated. Please don't edit by hand. Execute Editor command [ Edit > Rendering > Generate Shader Includes ] instead
//

#ifndef GPUSHADOWRAY_CS_HLSL
#define GPUSHADOWRAY_CS_HLSL
// Generated from SpectralPathTracer.GpuShadowRay
// PackingRules = Exact
struct GpuShadowRay
{
    float3 Origin;
    float MaxDistance;
    float3 Direction;
    uint ProbeVertex;
    float4 Contribution;
};


#endif
