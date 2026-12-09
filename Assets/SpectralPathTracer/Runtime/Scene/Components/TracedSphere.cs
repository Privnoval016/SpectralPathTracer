using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * An analytic sphere the path tracer intersects.
     * </summary>
     */
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class TracedSphere : TracedQuadric
    {
        #region Private Fields

        private const float UniformScaleTolerance = 1e-4f; // how far apart the scale axes can be and still count as uniform

        #endregion

        #region Inspector Fields

        [field: Tooltip("Radius in the GameObject's local space.")]
        [field: Min(0.0001f)]
        [field: SerializeField] public float Radius { get; private set; } = 0.5f;

        #endregion

        #region Properties

        public override UvMapping Uv => UvMapping.Sphere;

        /**
         * <summary>
         * The sphere as a quadric in its own local space: x^2 + y^2 + z^2 - r^2 = 0.
         * </summary>
         */
        public override Matrix4x4 LocalQuadric
        {
            get
            {
                Matrix4x4 q = Matrix4x4.identity;
                q.m33 = -Radius * Radius;
                return q;
            }
        }

        #endregion

        public override bool TryGetLight(out GpuLight light, out string problem)
        {
            // a stretched sphere packs points unevenly so only a round one can be sampled
            if (!IsUniform(transform.lossyScale))
            {
                light = default;
                problem = $"{name} is a stretched sphere that next-event estimation can't sample evenly so its light is only found by bounces.";
                return false;
            }

            Matrix4x4 shapeToWorld = transform.localToWorldMatrix * Matrix4x4.Scale(Vector3.one * Radius);
            float worldRadius = ((Vector3)shapeToWorld.GetColumn(0)).magnitude;

            light = new GpuLight
            {
                ShapeToWorld = shapeToWorld,
                Shape = (int)LightShape.Sphere,
                Area = 4f * Mathf.PI * worldRadius * worldRadius
            };
            problem = null;


            return true;
        }

        #region Helpers

        private static bool IsUniform(Vector3 scale)
        {
            float largest = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            float smallest = Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));


            return largest - smallest <= UniformScaleTolerance * largest;
        }

        #endregion
    }
}
