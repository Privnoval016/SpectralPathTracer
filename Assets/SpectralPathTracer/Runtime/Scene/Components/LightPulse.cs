using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * A pulse of light every lamp emits at time zero, and the moment after it that the image shows.
     * </summary>
     */
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class LightPulse : MonoBehaviour
    {
        #region Inspector Fields

        [field: Tooltip("How long after the pulse the image shows, as meters light travels in air; Timeline can animate this.")]
        [field: Min(0f)]
        [field: SerializeField] public float Elapsed { get; private set; } = 1f;

        [field: Tooltip("How much travel the image gathers around that moment, in meters; shorter is sharper and noisier.")]
        [field: Min(0.001f)]
        [field: SerializeField] public float Window { get; private set; } = 0.05f;

        [field: Tooltip("Count the last leg to the camera, the raw arrival time a real camera records, instead of when light reaches each point.")]
        [field: SerializeField] public bool AtCamera { get; private set; }

        #endregion

        #region Properties

        public static LightPulse Active { get; private set; } // the pulse the renderer times light by, if there is one

        public PulseGate Gate => new PulseGate(true, Elapsed, Window, AtCamera);

        #endregion

        private void OnEnable()
        {
            Active = this;
        }

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }
    }
}
