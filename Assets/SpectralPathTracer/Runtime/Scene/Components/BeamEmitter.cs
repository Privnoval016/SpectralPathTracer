using UnityEngine;

namespace SpectralPathTracer
{
    // a collimated beam along forward, the Emitter strength is its irradiance
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Emitter))]
    public class BeamEmitter : MonoBehaviour
    {
        #region Inspector Fields

        [field: Tooltip("The aperture's width and height in meters, across the beam.")]
        [field: SerializeField] public Vector2 Size { get; private set; } = new Vector2(0.01f, 0.1f);

        #endregion

        #region Properties

        public Emitter Emitter => GetComponent<Emitter>();

        /**
         * <summary>
         * The beam's light record, its aperture as the unit square scaled to its size.
         * </summary>
         */
        public GpuLight Light
        {
            get
            {
                Matrix4x4 shapeToWorld = transform.localToWorldMatrix * Matrix4x4.Scale(new Vector3(Size.x, Size.y, 1f));


                return new GpuLight
                {
                    ShapeToWorld = shapeToWorld,
                    Shape = (int)LightShape.Beam,
                    ObjectIndex = -1, // a beam isn't an object the camera can hit
                    Area = Vector3.Cross(shapeToWorld.GetColumn(0), shapeToWorld.GetColumn(1)).magnitude
                };
            }
        }

        #endregion

        private void OnEnable()
        {
            TracedRegistry.Register(this);
        }

        private void OnDisable()
        {
            TracedRegistry.Unregister(this);
        }

        private void OnValidate()
        {
            Size = Vector2.Max(Size, Vector2.zero);
            TracedRegistry.MarkChanged();
        }
    }
}
