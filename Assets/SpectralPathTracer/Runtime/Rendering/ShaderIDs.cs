using UnityEngine;

namespace SpectralPathTracer
{
    public static class ShaderIDs
    {
        public static readonly int AccumulationID = Shader.PropertyToID("_Accumulation");
        public static readonly int SplatsID = Shader.PropertyToID("_Splats");
        public static readonly int PixelCountID = Shader.PropertyToID("_PixelCount");
        public static readonly int CameraWeightID = Shader.PropertyToID("_CameraWeight");
        public static readonly int LightWeightID = Shader.PropertyToID("_LightWeight");
        public static readonly int DisplayID = Shader.PropertyToID("_Display");
        public static readonly int GamutMappingID = Shader.PropertyToID("_GamutMapping");
        public static readonly int ToneMappingID = Shader.PropertyToID("_ToneMapping");
        public static readonly int ResolutionID = Shader.PropertyToID("_Resolution");
        public static readonly int RayCountID = Shader.PropertyToID("_RayCount");
        public static readonly int WaveStartID = Shader.PropertyToID("_WaveStart");
        public static readonly int SampleIndexID = Shader.PropertyToID("_SampleIndex");
        public static readonly int QueueInID = Shader.PropertyToID("_QueueIn");
        public static readonly int QueueOutID = Shader.PropertyToID("_QueueOut");
        public static readonly int CountersID = Shader.PropertyToID("_Counters");
        public static readonly int ArgsID = Shader.PropertyToID("_Args");
        public static readonly int QueueInOffsetID = Shader.PropertyToID("_QueueInOffset");
        public static readonly int QueueOutOffsetID = Shader.PropertyToID("_QueueOutOffset");

        public static readonly int RaysID = Shader.PropertyToID("_Rays");
        public static readonly int HitsID = Shader.PropertyToID("_Hits");
        public static readonly int PathsID = Shader.PropertyToID("_Paths");
        public static readonly int DepthID = Shader.PropertyToID("_Depth");
        public static readonly int LivePathsID = Shader.PropertyToID("_LivePaths");
        public static readonly int LightPathsID = Shader.PropertyToID("_LightPaths");
        public static readonly int LightVerticesID = Shader.PropertyToID("_LightVertices");
        public static readonly int LightVerticesReadID = Shader.PropertyToID("_LightVerticesRead");
        public static readonly int LightSumsID = Shader.PropertyToID("_LightSums");
        public static readonly int SplatRaysID = Shader.PropertyToID("_SplatRays");
        public static readonly int VisibleID = Shader.PropertyToID("_Visible");

        public static readonly int ObjectsID = Shader.PropertyToID("_Objects");
        public static readonly int MaterialsID = Shader.PropertyToID("_Materials");
        public static readonly int SpectraID = Shader.PropertyToID("_Spectra");
        public static readonly int LinesID = Shader.PropertyToID("_Lines");
        public static readonly int AlbedoColorsID = Shader.PropertyToID("_AlbedoColors");
        public static readonly int AlbedoCoefficientsID = Shader.PropertyToID("_AlbedoCoefficients");
        public static readonly int EnvironmentColorsID = Shader.PropertyToID("_EnvironmentColors");
        public static readonly int EnvironmentCoefficientsID = Shader.PropertyToID("_EnvironmentCoefficients");
        public static readonly int EnvironmentRowsID = Shader.PropertyToID("_EnvironmentRows");
        public static readonly int EnvironmentColumnID = Shader.PropertyToID("_EnvironmentColumn");
        public static readonly int WavelengthCdfID = Shader.PropertyToID("_WavelengthCdf");
        public static readonly int SpectralAccumulationID = Shader.PropertyToID("_SpectralAccumulation");
        public static readonly int ObjectCountID = Shader.PropertyToID("_ObjectCount");
        public static readonly int LightsID = Shader.PropertyToID("_Lights");
        public static readonly int LightCountID = Shader.PropertyToID("_LightCount");
        public static readonly int LightAliasID = Shader.PropertyToID("_LightAlias");
        public static readonly int PlanesID = Shader.PropertyToID("_Planes");
        public static readonly int VolumesID = Shader.PropertyToID("_Volumes");
        public static readonly int VolumeCountID = Shader.PropertyToID("_VolumeCount");
        public static readonly int MeshNodesID = Shader.PropertyToID("_MeshNodes");
        public static readonly int MeshTrianglesID = Shader.PropertyToID("_MeshTriangles");
        public static readonly int MeshPositionsID = Shader.PropertyToID("_MeshPositions");
        public static readonly int MeshNormalsID = Shader.PropertyToID("_MeshNormals");
        public static readonly int ProbePathsID = Shader.PropertyToID("_ProbePaths");
        public static readonly int ProbeVerticesID = Shader.PropertyToID("_ProbeVertices");
        public static readonly int ProbeSpectrumID = Shader.PropertyToID("_ProbeSpectrum");
        public static readonly int ShadowRaysID = Shader.PropertyToID("_ShadowRays");
        public static readonly int ShadowQueueID = Shader.PropertyToID("_ShadowQueue");

        public static readonly int FrameConstantsID = Shader.PropertyToID("FrameConstants");
    }
}