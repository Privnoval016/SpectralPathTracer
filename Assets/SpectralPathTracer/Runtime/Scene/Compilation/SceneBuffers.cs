using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The scene's GPU buffers imported into this frame's render graph.
     * </summary>
     */
    public readonly struct SceneBuffers
    {
        #region Properties

        public BufferHandle Objects { get; }
        public BufferHandle Materials { get; }
        public BufferHandle Spectra { get; }
        public BufferHandle Lines { get; }
        public BufferHandle WavelengthCdf { get; }
        public TextureHandle AlbedoColors { get; }
        public TextureHandle AlbedoCoefficients { get; }
        public int ObjectCount { get; }
        public BufferHandle Lights { get; }
        public int LightCount { get; }
        public BufferHandle LightAlias { get; }
        public BufferHandle Planes { get; }
        public BufferHandle Volumes { get; }
        public int VolumeCount { get; }
        public BufferHandle MeshNodes { get; }
        public BufferHandle MeshTriangles { get; }
        public BufferHandle MeshPositions { get; }
        public BufferHandle MeshNormals { get; }
        public TextureHandle EnvironmentColors { get; }
        public TextureHandle EnvironmentCoefficients { get; }
        public BufferHandle EnvironmentRows { get; }
        public BufferHandle EnvironmentColumn { get; }

        #endregion

        public SceneBuffers(BufferHandle objects, BufferHandle materials, BufferHandle spectra, BufferHandle lines, BufferHandle wavelengthCdf, TextureHandle albedoColors, TextureHandle albedoCoefficients, int objectCount, BufferHandle lights, int lightCount, BufferHandle lightAlias, BufferHandle planes, BufferHandle volumes, int volumeCount, BufferHandle meshNodes, BufferHandle meshTriangles, BufferHandle meshPositions, BufferHandle meshNormals, TextureHandle environmentColors, TextureHandle environmentCoefficients, BufferHandle environmentRows, BufferHandle environmentColumn)
        {
            Objects = objects;
            Materials = materials;
            Spectra = spectra;
            Lines = lines;
            WavelengthCdf = wavelengthCdf;
            AlbedoColors = albedoColors;
            AlbedoCoefficients = albedoCoefficients;
            ObjectCount = objectCount;
            Lights = lights;
            LightCount = lightCount;
            LightAlias = lightAlias;
            Planes = planes;
            Volumes = volumes;
            VolumeCount = volumeCount;
            MeshNodes = meshNodes;
            MeshTriangles = meshTriangles;
            MeshPositions = meshPositions;
            MeshNormals = meshNormals;
            EnvironmentColors = environmentColors;
            EnvironmentCoefficients = environmentCoefficients;
            EnvironmentRows = environmentRows;
            EnvironmentColumn = environmentColumn;
        }

        /**
         * <summary>
         * Declares that a pass reads every scene table.
         * </summary>
         * <param name="builder">The pass's builder.</param>
         */
        public void Declare(IBaseRenderGraphBuilder builder)
        {
            builder.UseBuffer(Objects, AccessFlags.Read);
            builder.UseBuffer(Materials, AccessFlags.Read);
            builder.UseBuffer(Spectra, AccessFlags.Read);
            builder.UseBuffer(Lines, AccessFlags.Read);
            builder.UseBuffer(WavelengthCdf, AccessFlags.Read);
            builder.UseTexture(AlbedoColors, AccessFlags.Read);
            builder.UseTexture(AlbedoCoefficients, AccessFlags.Read);
            builder.UseBuffer(Lights, AccessFlags.Read);
            builder.UseBuffer(LightAlias, AccessFlags.Read);
            builder.UseBuffer(Planes, AccessFlags.Read);
            builder.UseBuffer(Volumes, AccessFlags.Read);
            builder.UseBuffer(MeshNodes, AccessFlags.Read);
            builder.UseBuffer(MeshTriangles, AccessFlags.Read);
            builder.UseBuffer(MeshPositions, AccessFlags.Read);
            builder.UseBuffer(MeshNormals, AccessFlags.Read);
            builder.UseTexture(EnvironmentColors, AccessFlags.Read);
            builder.UseTexture(EnvironmentCoefficients, AccessFlags.Read);
            builder.UseBuffer(EnvironmentRows, AccessFlags.Read);
            builder.UseBuffer(EnvironmentColumn, AccessFlags.Read);
        }

        /**
         * <summary>
         * Binds every scene table declared in SceneData.hlsl to a kernel.
         * </summary>
         * <param name="cmd">The command buffer to record into.</param>
         * <param name="shader">The shader to bind them to.</param>
         * <param name="kernel">The kernel to bind them to.</param>
         */
        public void Bind(ComputeCommandBuffer cmd, ComputeShader shader, int kernel)
        {
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.ObjectsID, Objects);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.MaterialsID, Materials);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.SpectraID, Spectra);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.LinesID, Lines);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.WavelengthCdfID, WavelengthCdf);
            cmd.SetComputeTextureParam(shader, kernel, ShaderIDs.AlbedoColorsID, AlbedoColors);
            cmd.SetComputeTextureParam(shader, kernel, ShaderIDs.AlbedoCoefficientsID, AlbedoCoefficients);
            cmd.SetComputeIntParam(shader, ShaderIDs.ObjectCountID, ObjectCount);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.LightsID, Lights);
            cmd.SetComputeIntParam(shader, ShaderIDs.LightCountID, LightCount);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.LightAliasID, LightAlias);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.PlanesID, Planes);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.VolumesID, Volumes);
            cmd.SetComputeIntParam(shader, ShaderIDs.VolumeCountID, VolumeCount);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.MeshNodesID, MeshNodes);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.MeshTrianglesID, MeshTriangles);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.MeshPositionsID, MeshPositions);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.MeshNormalsID, MeshNormals);
            cmd.SetComputeTextureParam(shader, kernel, ShaderIDs.EnvironmentColorsID, EnvironmentColors);
            cmd.SetComputeTextureParam(shader, kernel, ShaderIDs.EnvironmentCoefficientsID, EnvironmentCoefficients);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.EnvironmentRowsID, EnvironmentRows);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.EnvironmentColumnID, EnvironmentColumn);
        }
    }
}
