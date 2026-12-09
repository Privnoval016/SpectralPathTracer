using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The emitting shapes next-event estimation can pick a point on, uploaded as one table.
     * </summary>
     */
    public class LightTable
    {
        #region Constants

        private const float UniformPickShare = 0.1f; // spread evenly so no light ever has 0 chance

        #endregion

        #region Private Fields

        private readonly List<GpuLight> _lightData = new List<GpuLight>();
        private readonly List<float> _powers = new List<float>();
        private readonly List<float> _probabilities = new List<float>();
        private readonly GrowableBuffer<GpuLight> _lights = new GrowableBuffer<GpuLight>("PathTracerLights");
        private readonly AliasTable _alias = new AliasTable("PathTracerLightAlias");
        private readonly HashSet<TracedShape> _warned = new HashSet<TracedShape>(); // shapes already reported so a rebuild doesn't repeat it

        #endregion

        #region Properties

        public int Count => _lightData.Count;

        /**
         * <summary>
         * The luminance power every light in the table gives off together.
         * </summary>
         */
        public float TotalPower
        {
            get
            {
                float total = 0f;
                foreach (float power in _powers)
                    total += power;


                return total;
            }
        }

        #endregion

        public void Clear()
        {
            _lightData.Clear();
            _powers.Clear();
        }

        /**
         * <summary>
         * Adds a shape to the table when it emits and its surface can be sampled evenly.
         * </summary>
         * <param name="shape">The shape.</param>
         * <param name="objectIndex">The shape's index in the object table.</param>
         * <param name="materialIndex">The shape's material entry, where its emission lives.</param>
         * <param name="emission">The linear RGB radiance of the shape's material entry.</param>
         * <returns>The shape's light index, or -1 when it isn't in the table.</returns>
         */
        public int Add(TracedShape shape, int objectIndex, int materialIndex, Vector3 emission)
        {
            if (emission == Vector3.zero)
                return -1;

            if (!shape.TryGetLight(out GpuLight light, out string problem))
            {
                if (problem != null && _warned.Add(shape))
                    Debug.LogWarning(problem, shape);

                return -1;
            }

            light.ObjectIndex = objectIndex; // the shape has no idea where it sits in the object table
            light.MaterialIndex = materialIndex;
            _lightData.Add(light);

            float luminance = Mathf.Max(Cie.LinearSrgbToXyz(emission).y, 0f);
            _powers.Add(Mathf.PI * light.Area * luminance); // a one-sided diffuse emitter sends pi A L


            return _lightData.Count - 1;
        }

        /**
         * <summary>
         * Adds a collimated beam to the table.
         * </summary>
         * <param name="beam">The beam.</param>
         * <param name="materialIndex">The beam's material entry, where its emission lives.</param>
         * <param name="emission">The linear RGB irradiance across the beam.</param>
         */
        public void Add(BeamEmitter beam, int materialIndex, Vector3 emission)
        {
            GpuLight light = beam.Light;
            light.MaterialIndex = materialIndex;
            _lightData.Add(light);

            float luminance = Mathf.Max(Cie.LinearSrgbToXyz(emission).y, 0f);
            _powers.Add(light.Area * luminance); // a beam sends E A with no pi since it has one direction
        }

        public void Upload()
        {
            AssignProbabilities();
            _alias.Build(_probabilities);

            _lights.Upload(_lightData); // empty table still gets one record so the buffer always binds
            _alias.Upload();
        }

        public BufferHandle Import(RenderGraph renderGraph)
        {
            return _lights.Import(renderGraph);
        }

        public BufferHandle ImportAlias(RenderGraph renderGraph)
        {
            return _alias.Import(renderGraph);
        }

        public void Dispose()
        {
            _lights.Dispose();
            _alias.Dispose();
        }

        #region Helpers

        /**
         * <summary>
         * Gives each light a chance mostly by its power and partly evenly.
         * </summary>
         */
        private void AssignProbabilities()
        {
            float total = 0f;
            foreach (float power in _powers)
                total += power;

            _probabilities.Clear();
            for (int i = 0; i < _lightData.Count; i++)
            {
                float share = total > 0f ? _powers[i] / total : 1f / _lightData.Count; // lights with no luminance at all share evenly
                float probability = (1f - UniformPickShare) * share + UniformPickShare / _lightData.Count;
                _probabilities.Add(probability);

                GpuLight light = _lightData[i];
                light.PickProbability = probability;
                _lightData[i] = light; // the list hands back a copy so put it back
            }
        }

        #endregion
    }
}
