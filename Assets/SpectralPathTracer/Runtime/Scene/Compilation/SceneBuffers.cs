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

        #endregion

        public SceneBuffers(BufferHandle objects, BufferHandle materials, BufferHandle spectra, BufferHandle lines, BufferHandle wavelengthCdf, TextureHandle albedoColors, TextureHandle albedoCoefficients, int objectCount, BufferHandle lights, int lightCount, BufferHandle lightAlias, BufferHandle planes, BufferHandle volumes, int volumeCount)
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
        }
    }
}
