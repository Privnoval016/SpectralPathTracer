using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A triangular prism, an isosceles triangle in the GameObject's local xy plane with its apex up, extruded along z.
     * </summary>
     */
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class TracedPrism : TracedConvex
    {
        #region Inspector Fields

        [field: Tooltip("Width of the triangle's base in the GameObject's local space.")]
        [field: Min(0.0001f)]
        [field: SerializeField] public float Side { get; private set; } = 0.2f;

        [field: Tooltip("The angle at the apex in degrees; 60 is equilateral and smaller is a thinner wedge that bends light less.")]
        [field: Range(1f, 179f)]
        [field: SerializeField] public float ApexAngle { get; private set; } = 60f;

        [field: Tooltip("How far the triangle is extruded along local z.")]
        [field: Min(0.0001f)]
        [field: SerializeField] public float Length { get; private set; } = 0.3f;

        #endregion

        protected override Vector4[] LocalPlanes()
        {
            float halfApex = 0.5f * ApexAngle * Mathf.Deg2Rad;
            float height = 0.5f * Side / Mathf.Tan(halfApex);
            float slope = 0.5f * Side / Mathf.Sin(halfApex);
            float inradius = Side * height / (Side + 2f * slope); // twice the area over the perimeter, the center to every side

            // the slopes' outward normals lean out from vertical by half the apex angle
            float nx = Mathf.Cos(halfApex);
            float ny = Mathf.Sin(halfApex);


            return new[]
            {
                new Vector4(0f, -1f, 0f, inradius), // the base
                new Vector4(nx, ny, 0f, inradius), // the right slope
                new Vector4(-nx, ny, 0f, inradius), // the left slope
                new Vector4(0f, 0f, 1f, Length * 0.5f), // the back cap
                new Vector4(0f, 0f, -1f, Length * 0.5f) // the front cap
            };
        }
    }
}
