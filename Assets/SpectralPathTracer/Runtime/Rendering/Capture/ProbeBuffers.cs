using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The path inspector's records imported into this frame's render graph.
     * </summary>
     */
    public readonly struct ProbeBuffers
    {
        #region Properties

        public BufferHandle Paths { get; }
        public BufferHandle Vertices { get; }
        public BufferHandle Spectrum { get; }

        #endregion

        public ProbeBuffers(BufferHandle paths, BufferHandle vertices, BufferHandle spectrum)
        {
            Paths = paths;
            Vertices = vertices;
            Spectrum = spectrum;
        }

        /**
         * <summary>
         * Declares that a pass may write the probe's records.
         * </summary>
         * <param name="builder">The pass's builder.</param>
         */
        public void Declare(IBaseRenderGraphBuilder builder)
        {
            builder.UseBuffer(Paths, AccessFlags.ReadWrite);
            builder.UseBuffer(Vertices, AccessFlags.ReadWrite);
            builder.UseBuffer(Spectrum, AccessFlags.ReadWrite);
        }

        /**
         * <summary>
         * Binds the probe's records declared in Probe.hlsl to a kernel.
         * </summary>
         * <param name="cmd">The command buffer to record into.</param>
         * <param name="shader">The shader to bind them to.</param>
         * <param name="kernel">The kernel to bind them to.</param>
         */
        public void Bind(ComputeCommandBuffer cmd, ComputeShader shader, int kernel)
        {
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.ProbePathsID, Paths);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.ProbeVerticesID, Vertices);
            cmd.SetComputeBufferParam(shader, kernel, ShaderIDs.ProbeSpectrumID, Spectrum);
        }
    }
}
