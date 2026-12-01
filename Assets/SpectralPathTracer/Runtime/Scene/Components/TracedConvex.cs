using System.Collections.Generic;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A convex solid, the points inside every one of its planes, each plane (n, h) in local space with n pointing out.
     * </summary>
     */
    public abstract class TracedConvex : TracedShape
    {
        #region Properties

        public override ShapeType Type => ShapeType.Convex;
        public override UvMapping Uv => UvMapping.Quad; // no face mapping yet so faces fall back to local xy

        #endregion

        public override void AddPlanes(List<Vector4> planes)
        {
            planes.AddRange(LocalPlanes());
        }

        /**
         * <summary>
         * The solid's faces in its local space.
         * </summary>
         * <returns>Each face as (n, h) with n the outward unit normal.</returns>
         */
        protected abstract Vector4[] LocalPlanes();
    }
}
