/**
 * <summary>
 * Every struct, enum and constant buffer generated from C#.
 * </summary>
 */

#ifndef SPT_GPU_DATA_INCLUDED
#define SPT_GPU_DATA_INCLUDED

// the generated constant buffer expects these from Unity's core shader library
#ifndef CBUFFER_START
#define CBUFFER_START(name) cbuffer name {
#define CBUFFER_END };
#endif

#include "../../Runtime/Rendering/GpuData/FrameConstants.cs.hlsl"
#include "../../Runtime/Rendering/Settings/Aov.cs.hlsl"
#include "../../Runtime/Rendering/Settings/LightSelection.cs.hlsl"
#include "../../Runtime/Rendering/Settings/ToneMapping.cs.hlsl"

#include "../../Runtime/Rendering/GpuData/GpuRay.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/GpuHit.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/GpuPathState.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/PathFlags.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/GpuLightVertex.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/LightVertexFlags.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/GpuSplatRay.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/QueueSizes.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/QueueOffsets.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/GpuShadowRay.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/ProbeSizes.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/ProbeEvent.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/ProbeShadow.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/GpuProbePath.cs.hlsl"
#include "../../Runtime/Rendering/GpuData/GpuProbeVertex.cs.hlsl"

#include "../../Runtime/Scene/GpuData/ShapeType.cs.hlsl"
#include "../../Runtime/Scene/GpuData/MaterialType.cs.hlsl"
#include "../../Runtime/Scene/GpuData/GpuObject.cs.hlsl"
#include "../../Runtime/Scene/GpuData/GpuBvhNode.cs.hlsl"
#include "../../Runtime/Scene/GpuData/GpuMaterial.cs.hlsl"
#include "../../Runtime/Scene/GpuData/SpectrumTables.cs.hlsl"
#include "../../Runtime/Scene/GpuData/WavelengthBins.cs.hlsl"
#include "../../Runtime/Scene/GpuData/UvMapping.cs.hlsl"
#include "../../Runtime/Scene/GpuData/LightShape.cs.hlsl"
#include "../../Runtime/Scene/GpuData/GpuLight.cs.hlsl"
#include "../../Runtime/Scene/GpuData/GpuAliasEntry.cs.hlsl"
#include "../../Runtime/Scene/GpuData/VolumeShape.cs.hlsl"
#include "../../Runtime/Scene/GpuData/GpuVolume.cs.hlsl"
#include "../../Runtime/Scene/GpuData/VolumePlacement.cs.hlsl"
#include "../../Runtime/Scene/GpuData/AlbedoTextures.cs.hlsl"
#include "../../Runtime/Spectra/Upsampling.cs.hlsl"

#endif
