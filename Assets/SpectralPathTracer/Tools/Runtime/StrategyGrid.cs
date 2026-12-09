using System.Collections.Generic;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Renders each (s, t) strategy of BDPT alone in Play Mode and tiles them by path length into one labeled image.
     * </summary>
     */
    [DisallowMultipleComponent]
    public class StrategyGrid : MonoBehaviour
    {
        #region Constants

        private const string OutputFolder = "Recordings/StrategyGrids";

        #endregion

        #region Private Fields

        private readonly List<Vector2Int> _strategies = new List<Vector2Int>(); // s and t of each tile, row by row
        private readonly List<int> _cells = new List<int>(); // where each tile sits in the grid

        private int _tile;
        private int _stepReport;
        private bool _capturing;
        private bool _wasRunInBackground;

        private TileSheet _sheet;

        #endregion

        #region Inspector Fields

        [field: Tooltip("The longest paths shown, in segments from the lamp to the camera; one row each.")]
        [field: Range(1, 5)]
        [field: SerializeField] public int MaxSegments { get; private set; } = 3;

        [field: Tooltip("Weight each strategy by MIS so the tiles add up to the image, or show what each finds alone.")]
        [field: SerializeField] public bool Weighted { get; private set; } = true;

        [field: Tooltip("Samples per pixel in every tile.")]
        [field: Min(1)]
        [field: SerializeField] public int SamplesPerTile { get; private set; } = 256;

        [field: Tooltip("GPU time to aim for per Unity frame while the grid renders, in milliseconds.")]
        [field: Min(1f)]
        [field: SerializeField] public float FrameBudgetMs { get; private set; } = 250f;

        #endregion

        private void OnEnable()
        {
            _wasRunInBackground = Application.runInBackground;
            Application.runInBackground = true;

            // only MIS runs every strategy
            PathTracerOverrides.Strategy = Strategy.Mis;
            PathTracerOverrides.StrategyViewWeighted = Weighted;
            PathTracerOverrides.TargetSamples = SamplesPerTile;
            PathTracerOverrides.FrameBudgetMs = FrameBudgetMs;

            ListStrategies();
            _sheet = new TileSheet(MaxSegments + 1, MaxSegments);
            _tile = 0;
            _capturing = false;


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
         * Places a finished tile in the grid and moves on to the next strategy.
         * </summary>
         * <param name="pixels">The tile's sRGB pixels, bottom row first.</param>
         * <param name="size">The capture's size in pixels.</param>
         */
        private void OnCaptured(Color32[] pixels, Vector2Int size)
        {
            // a capture can still land after the grid was stopped
            if (!enabled)
                return;

            Vector2Int strategy = _strategies[_tile];
            _sheet.Prepare(size);
            _sheet.PlaceTile(pixels, size, _cells[_tile]);
            _sheet.DrawLabel($"s{strategy.x} t{strategy.y}", _cells[_tile]);
            Debug.Log($"Strategy grid: tile {_tile + 1} of {_strategies.Count}, s {strategy.x} t {strategy.y}");

            _capturing = false;
            _tile++;
            if (_tile >= _strategies.Count)
            {
                string name = $"{gameObject.scene.name}-{(Weighted ? "weighted" : "unweighted")}";
                Debug.Log($"Strategy grid saved to {_sheet.Write(OutputFolder, name)}");
                enabled = false;
                return;
            }


            StepTo(_tile);
        }

        #region Helpers

        /**
         * <summary>
         * Lists every strategy up to the longest paths, one row per length with s counting up across it.
         * </summary>
         */
        private void ListStrategies()
        {
            _strategies.Clear();
            _cells.Clear();

            // k segments split k + 1 ways since s + t = k + 1
            for (int segments = 1; segments <= MaxSegments; segments++)
            {
                for (int s = 0; s <= segments; s++)
                {
                    _strategies.Add(new Vector2Int(s, segments + 1 - s));
                    _cells.Add((segments - 1) * (MaxSegments + 1) + s);
                }
            }
        }

        /**
         * <summary>
         * Shows the next tile's strategy and starts its accumulation from the first sample.
         * </summary>
         * <param name="tile">The tile to render, in the order ListStrategies made.</param>
         */
        private void StepTo(int tile)
        {
            PathTracerOverrides.StrategyView = _strategies[tile];
            PathTracerOverrides.RequestRestart();
            _stepReport = AccumulationProgress.Reports;
        }

        #endregion
    }
}
