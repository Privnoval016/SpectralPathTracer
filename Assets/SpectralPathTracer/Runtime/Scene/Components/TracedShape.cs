using System.Collections.Generic;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A shape the path tracer intersects. Registers itself with the scene while enabled.
     * </summary>
     */
    public abstract class TracedShape : MonoBehaviour
    {
        #region Inspector Fields

        [field: Tooltip("Surface material.")]
        [field: SerializeField] public SpectralMaterial Material { get; private set; }

        #endregion

        #region Properties

        public abstract ShapeType Type { get; }
        public abstract UvMapping Uv { get; }

        /**
         * <summary>
         * The shape's quadric in world space, or zero for shapes that aren't quadrics.
         * </summary>
         */
        public virtual Matrix4x4 WorldQuadric => Matrix4x4.zero;

        /**
         * <summary>
         * Maps world space into the space where the GPU intersects the shape's canonical form, such as the unit
         * square for a quad.
         * </summary>
         */
        public virtual Matrix4x4 WorldToShape => transform.worldToLocalMatrix;

        #endregion

        /**
         * <summary>
         * Describes the shape as a light that next-event estimation can pick points on.
         * </summary>
         * <param name="light">The light's shape, transform and area when this returns true.</param>
         * <param name="problem">Why the shape can't be a light right now, or null when there is nothing to report.</param>
         * <returns>True when a point can be picked evenly over the surface.</returns>
         */
        public virtual bool TryGetLight(out GpuLight light, out string problem)
        {
            light = default;
            problem = null; // shapes like planes can never be lights so there is nothing to report
            return false;
        }

        /**
         * <summary>
         * Adds the shape's faces as planes (n, h) in its local space, where n . x <= h inside.
         * </summary>
         * <param name="planes">The plane table being built.</param>
         */
        public virtual void AddPlanes(List<Vector4> planes)
        {
            // only convex solids have faces
        }

        /**
         * <summary>
         * Adds the shape's triangles and BVH to the mesh table.
         * </summary>
         * <param name="meshes">The mesh table being built.</param>
         * <returns>The shape's root node, or -1 for shapes that aren't meshes.</returns>
         */
        public virtual int AddMesh(MeshTable meshes)
        {
            return -1;
        }

        protected virtual void OnEnable()
        {
            TracedRegistry.Register(this);
        }

        protected virtual void OnDisable()
        {
            TracedRegistry.Unregister(this);
        }

        protected virtual void OnValidate()
        {
            TracedRegistry.MarkChanged();
        }
    }
}