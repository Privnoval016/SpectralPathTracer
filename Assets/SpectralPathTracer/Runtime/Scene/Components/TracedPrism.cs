using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A triangular prism, an equilateral triangle in the GameObject's local xy plane with its apex up, extruded along z.
     * </summary>
     */
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class TracedPrism : TracedConvex
    {
        #region Constants

        private const float Cos30 = 0.8660254f; // the slopes' normals are the base's turned by 120 degrees

        #endregion

        #region Inspector Fields

        [field: Tooltip("Length of each side of the triangle in the GameObject's local space.")]
        [field: Min(0.0001f)]
        [field: SerializeField] public float Side { get; private set; } = 0.2f;

        [field: Tooltip("How far the triangle is extruded along local z.")]
        [field: Min(0.0001f)]
        [field: SerializeField] public float Length { get; private set; } = 0.3f;

        #endregion

        protected override Vector4[] LocalPlanes()
        {
            float inradius = Side / (2f * Mathf.Sqrt(3f)); // the triangle's center to each side


            return new[]
            {
                new Vector4(0f, -1f, 0f, inradius), // the base
                new Vector4(Cos30, 0.5f, 0f, inradius), // the right slope
                new Vector4(-Cos30, 0.5f, 0f, inradius), // the left slope
                new Vector4(0f, 0f, 1f, Length * 0.5f), // the back cap
                new Vector4(0f, 0f, -1f, Length * 0.5f) // the front cap
            };
        }
    }
}
