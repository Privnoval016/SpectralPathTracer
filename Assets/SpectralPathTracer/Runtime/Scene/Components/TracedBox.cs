using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A box centered on the GameObject, its faces along the local axes.
     * </summary>
     */
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class TracedBox : TracedConvex
    {
        #region Inspector Fields

        [field: Tooltip("Width, height and depth in the GameObject's local space.")]
        [field: SerializeField] public Vector3 Size { get; private set; } = Vector3.one;

        #endregion

        protected override Vector4[] LocalPlanes()
        {
            Vector3 half = Size * 0.5f;


            return new[]
            {
                new Vector4(1f, 0f, 0f, half.x),
                new Vector4(-1f, 0f, 0f, half.x),
                new Vector4(0f, 1f, 0f, half.y),
                new Vector4(0f, -1f, 0f, half.y),
                new Vector4(0f, 0f, 1f, half.z),
                new Vector4(0f, 0f, -1f, half.z)
            };
        }
    }
}
