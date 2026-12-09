using UnityEngine;

namespace SpectralPathTracer
{
    [CreateAssetMenu(fileName = "PathTracerShaders", menuName = "Spectral Path Tracer/Path Tracer Shaders")]
    public class PathTracerShaders : ScriptableObject
    {
        #region Inspector Fields

        [field: Tooltip("Writes one camera ray per pixel.")]
        [field: SerializeField] public ComputeShader Generate { get; private set; }

        [field: Tooltip("Finds where each ray hits the scene.")]
        [field: SerializeField] public ComputeShader Intersect { get; private set; }

        [field: Tooltip("Turns each hit into light and the next bounce.")]
        [field: SerializeField] public ComputeShader Shade { get; private set; }

        [field: Tooltip("Traces each shadow ray and adds its light when nothing blocks it.")]
        [field: SerializeField] public ComputeShader Shadow { get; private set; }

        [field: Tooltip("Starts one light path per slot from a point on a lamp.")]
        [field: SerializeField] public ComputeShader GenerateLight { get; private set; }

        [field: Tooltip("Stores each light path's vertex and samples its next bounce.")]
        [field: SerializeField] public ComputeShader ShadeLight { get; private set; }

        [field: Tooltip("Splats each light vertex's light into its pixel when nothing blocks the camera.")]
        [field: SerializeField] public ComputeShader Connect { get; private set; }

        [field: Tooltip("Joins each camera vertex to its slot's light vertices in Strategy MIS.")]
        [field: SerializeField] public ComputeShader Join { get; private set; }

        [field: Tooltip("Writes each path's gathered light to its pixel.")]
        [field: SerializeField] public ComputeShader Resolve { get; private set; }

        [field: Tooltip("Sizes each bounce's dispatch from the queue of live paths.")]
        [field: SerializeField] public ComputeShader Args { get; private set; }

        [field: Tooltip("Folds the light paths' splats into the running sums each frame.")]
        [field: SerializeField] public ComputeShader Splat { get; private set; }

        [field: Tooltip("Turns linear radiance into displayable values.")]
        [field: SerializeField] public ComputeShader Display { get; private set; }

        #endregion

        #region Properties

        public bool IsComplete => Generate != null && Intersect != null && Shade != null && Shadow != null && GenerateLight != null && ShadeLight != null && Connect != null && Join != null && Resolve != null && Args != null && Splat != null && Display != null;

        #endregion
    }
}