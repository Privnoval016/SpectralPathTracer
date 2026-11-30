using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpectralPathTracer
{
    [Serializable]
    public struct LampPreset
    {
        [Tooltip("The name shown while the lamp is on.")]
        public string Name;

        [Tooltip("Where the lamp's spectrum comes from.")]
        public EmissionKind Kind;

        [Tooltip("The lamp's color, for the Color kind.")]
        [ColorUsage(false, false)]
        public Color Color;

        [Tooltip("The measured emission, for the Measured kind.")]
        public MeasuredSpectrum Spectrum;

        [Tooltip("The lamp's lines, for the Lines kind.")]
        public LineSpectrum Lines;

        [Tooltip("The temperature in kelvin, for the Blackbody kind.")]
        public float Temperature;
    }

    // cycles one emitter through a list of real lamps at the same luminance, by key in Play Mode or by an index Timeline animates
    [ExecuteAlways]
    [RequireComponent(typeof(Emitter))]
    public class LightSwitcher : MonoBehaviour
    {
        #region Private Fields

        private Emitter _emitter;
        private GUIStyle _labelStyle;

        #endregion

        #region Inspector Fields

        [field: Tooltip("The lamps to switch between, in order.")]
        [field: SerializeField] public List<LampPreset> Lamps { get; private set; } = new List<LampPreset>();

        [field: Tooltip("Which lamp is on; Timeline can animate this.")]
        [field: Min(0)]
        [field: SerializeField] public int Index { get; private set; }

        [field: Tooltip("Switches to the next lamp in Play Mode.")]
        [field: SerializeField] public InputAction Next { get; private set; } = new InputAction("Next", InputActionType.Button, "<Keyboard>/l");

        [field: Tooltip("Shows the lamp's name in the corner of the Game view in Play Mode.")]
        [field: SerializeField] public bool ShowLabel { get; private set; } = true;

        #endregion

        private void OnEnable()
        {
            _emitter = GetComponent<Emitter>();
            Next.Enable();
            Apply();
        }

        private void OnDisable()
        {
            Next.Disable();
        }

        // animation writes the index before LateUpdate, and the scene compiles after it
        private void LateUpdate()
        {
            if (Application.isPlaying && Next.WasPressedThisFrame() && Lamps.Count > 0)
                Index = (Index + 1) % Lamps.Count;

            Apply();
        }

        // Edit Mode runs no LateUpdate, so editing the list or the index applies it here
        private void OnValidate()
        {
            if (TryGetComponent(out _emitter))
                Apply();
        }

        private void OnGUI()
        {
            if (!Application.isPlaying || !ShowLabel || Lamps.Count == 0)
                return;

            _labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
            GUI.Label(new Rect(24f, 16f, 800f, 40f), Current().Name, _labelStyle);
        }

        #region Helpers

        private LampPreset Current()
        {
            return Lamps[Mathf.Clamp(Index, 0, Lamps.Count - 1)];
        }

        private void Apply()
        {
            if (_emitter == null || Lamps.Count == 0)
                return;

            LampPreset lamp = Current();
            _emitter.SetLight(lamp.Kind, lamp.Color, lamp.Spectrum, lamp.Lines, lamp.Temperature);
        }

        #endregion
    }
}
