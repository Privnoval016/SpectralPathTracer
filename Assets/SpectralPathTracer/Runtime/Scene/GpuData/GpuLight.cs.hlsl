//
// This file was automatically generated. Please don't edit by hand. Execute Editor command [ Edit > Rendering > Generate Shader Includes ] instead
//

#ifndef GPULIGHT_CS_HLSL
#define GPULIGHT_CS_HLSL
// Generated from SpectralPathTracer.GpuLight
// PackingRules = Exact
struct GpuLight
{
    float4x4 ShapeToWorld;
    int Shape;
    int ObjectIndex;
    float Area;
    float PickProbability;
    int MaterialIndex;
    int Padding0;
    int Padding1;
    int Padding2;
};


#endif
