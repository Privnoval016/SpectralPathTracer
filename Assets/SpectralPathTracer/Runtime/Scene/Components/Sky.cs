using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The scene's environment.
     * </summary>
     */
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class Sky : MonoBehaviour
    {
        #region Inspector Fields

        [Tooltip("Color straight up.")]
        [SerializeField, ColorUsage(false, true)] private Color zenithColor = SkyColors.Default.Zenith;

        [Tooltip("Color at the horizon.")]
        [SerializeField, ColorUsage(false, true)] private Color horizonColor = SkyColors.Default.Horizon;

        [Tooltip("Color below the horizon.")]
        [SerializeField, ColorUsage(false, true)] private Color groundColor = SkyColors.Default.Ground;

        [Tooltip("A 360 degree HDR photo shown instead of the three colors; turn on Read/Write in its import settings.")]
        [SerializeField] private Texture2D environment;

        [Tooltip("Multiplies the photo's brightness.")]
        [SerializeField, Min(0f)] private float environmentStrength = 1f;

        [Tooltip("Turns the photo around the up axis, in degrees.")]
        [SerializeField, Range(0f, 360f)] private float environmentRotation;

        #endregion


        #region Properties

        public SkyColors Colors => new SkyColors(zenithColor, horizonColor, groundColor);
        public Texture2D Environment => environment;
        public float EnvironmentStrength => environmentStrength;
        public float EnvironmentRotation => environmentRotation;

        #endregion

        private void OnEnable()
        {
            TracedRegistry.Register(this);
        }

        private void OnDisable()
        {
            TracedRegistry.Unregister(this);
        }
    }
}
