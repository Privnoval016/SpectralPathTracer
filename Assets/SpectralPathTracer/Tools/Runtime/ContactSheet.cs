using UnityEngine;

namespace SpectralPathTracer
{
    // renders the scene locked at each wavelength from 400 to 700 nm in Play Mode and tiles the results into one labeled image
    [DisallowMultipleComponent]
    public class ContactSheet : MonoBehaviour
    {
        #region Constants

        private const float FirstWavelength = 400f; // nm, the first tile
        private const float Step = 20f; // nm between tiles
        private const int Columns = 4;
        private const int Rows = 4; // 16 tiles so the last one is 700 nm

        private const string OutputFolder = "Recordings/ContactSheets";

        #endregion

        #region Private Fields

        private int _tile;
        private int _stepReport;
        private bool _capturing;
        private bool _wasRunInBackground;

        private TileSheet _sheet;

        #endregion

        #region Inspector Fields

        [field: Tooltip("Samples per pixel in every tile.")]
        [field: Min(1)]
        [field: SerializeField] public int SamplesPerTile { get; private set; } = 64;

        [field: Tooltip("GPU time to aim for per Unity frame while the sheet renders, in milliseconds.")]
        [field: Min(1f)]
        [field: SerializeField] public float FrameBudgetMs { get; private set; } = 250f;

        #endregion

        private void OnEnable()
        {
            _wasRunInBackground = Application.runInBackground;
            Application.runInBackground = true;

            PathTracerOverrides.Spectral = true;
            PathTracerOverrides.TargetSamples = SamplesPerTile;
            PathTracerOverrides.FrameBudgetMs = FrameBudgetMs;

            _tile = 0;
            _capturing = false;
            _sheet = new TileSheet(Columns, Rows);


            StepTo(_tile);
        }

        private void OnDisable()
        {
            Application.runInBackground = _wasRunInBackground;
            PathTracerOverrides.Clear();
        }

        private void Update()
        {
            // a report from before the step still describes the last tile
            if (_capturing || AccumulationProgress.Reports == _stepReport || AccumulationProgress.Samples < SamplesPerTile)
                return;

            _capturing = true;
            DisplayCapture.Request(OnCaptured);
        }

        /**
         * <summary>
         * Places a finished tile in the sheet and moves on to the next wavelength.
         * </summary>
         * <param name="pixels">The tile's sRGB pixels, bottom row first.</param>
         * <param name="size">The capture's size in pixels.</param>
         */
        private void OnCaptured(Color32[] pixels, Vector2Int size)
        {
            // a capture can still land after the sheet was stopped
            if (!enabled)
                return;

            // the sheet is the size of one capture so the grid exactly fills a frame
            _sheet.Prepare(size);
            _sheet.PlaceTile(pixels, size, _tile);
            _sheet.DrawLabel($"{Wavelength(_tile):F0}nm", _tile);
            Debug.Log($"Contact sheet: tile {_tile + 1} of {Columns * Rows} at {Wavelength(_tile):F0} nm");

            _capturing = false;
            _tile++;
            if (_tile >= Columns * Rows)
            {
                string path = _sheet.Write(OutputFolder, gameObject.scene.name);
                Debug.Log($"Contact sheet saved to {path}");
                enabled = false;
                return;
            }


            StepTo(_tile);
        }

        #region Helpers

        private static float Wavelength(int tile) => FirstWavelength + tile * Step;

        /**
         * <summary>
         * Locks the next tile's wavelength and starts its accumulation from the first sample.
         * </summary>
         * <param name="tile">The tile to render, 0 for the top left.</param>
         */
        private void StepTo(int tile)
        {
            PathTracerOverrides.LockedWavelength = Wavelength(tile);
            PathTracerOverrides.RequestRestart();
            _stepReport = AccumulationProgress.Reports;
        }

        #endregion
    }
}
