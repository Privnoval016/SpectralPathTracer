using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A triangle mesh traced through its own BVH, in the GameObject's local space.
     * </summary>
     */
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class TracedMesh : TracedShape
    {
        #region Inspector Fields

        [field: Tooltip("The mesh to trace; its import settings must allow reading.")]
        [field: SerializeField] public Mesh Mesh { get; private set; }

        #endregion

        #region Properties

        public override ShapeType Type => ShapeType.Mesh;
        public override UvMapping Uv => UvMapping.Plane;

        #endregion

        public override int AddMesh(MeshTable meshes)
        {
            // an empty slot traces nothing
            return Mesh != null && Mesh.isReadable ? meshes.Add(Mesh) : -1;
        }
    }
}
