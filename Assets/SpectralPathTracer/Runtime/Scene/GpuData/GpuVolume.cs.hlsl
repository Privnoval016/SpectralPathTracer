//
// This file was automatically generated. Please don't edit by hand. Execute Editor command [ Edit > Rendering > Generate Shader Includes ] instead
//

#ifndef GPUVOLUME_CS_HLSL
#define GPUVOLUME_CS_HLSL
// Generated from SpectralPathTracer.GpuVolume
// PackingRules = Exact
struct GpuVolume
{
    float4x4 WorldToLocal;
    int Shape;
    float Extinction;
    float Albedo;
    float Anisotropy;
    float WavelengthExponent;
    float Padding0;
    float Padding1;
    float Padding2;
};


#endif
