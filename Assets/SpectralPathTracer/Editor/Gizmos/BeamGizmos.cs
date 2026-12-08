using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Draws each beam's aperture and a few of its parallel rays in the Scene view.
     * </summary>
     */
    public static class BeamGizmos
    {
        #region Private Fields

        private const float RayLength = 2f; // meters of beam drawn past the aperture

        #endregion

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void DrawBeam(BeamEmitter beam, GizmoType gizmoType)
        {
            Gizmos.matrix = beam.transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(beam.Size.x, beam.Size.y, 0f));

            // the corners and the center all travel the same way
            Vector2 half = beam.Size * 0.5f;
            foreach (Vector3 start in new[] { Vector3.zero, new Vector3(half.x, half.y, 0f), new Vector3(-half.x, half.y, 0f), new Vector3(half.x, -half.y, 0f), new Vector3(-half.x, -half.y, 0f) })
                Gizmos.DrawLine(start, start + Vector3.forward * RayLength);
        }
    }
}
