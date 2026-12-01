using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The measured spectra and spectral lines materials point into, uploaded as two tables.
     * </summary>
     */
    public class SpectrumPool
    {
        #region Private Fields

        private readonly List<float> _spectrumData = new List<float>(); // measured spectra, 95 values each
        private readonly List<Vector4> _lineData = new List<Vector4>(); // spectral lines, (center, sigma, peak, 0) each

        private readonly GrowableBuffer<float> _spectrumTables = new GrowableBuffer<float>("PathTracerSpectra");
        private readonly GrowableBuffer<Vector4> _lines = new GrowableBuffer<Vector4>("PathTracerLines");

        #endregion

        #region Properties

        public int LineCount => _lineData.Count;

        #endregion

        public void Clear()
        {
            _spectrumData.Clear();
            _lineData.Clear();
        }

        /**
         * <summary>
         * Appends one resampled spectrum to the spectrum buffer.
         * </summary>
         * <param name="values">The spectrum on the fixed 5 nm grid.</param>
         * <returns>The table's index, counted in whole spectra.</returns>
         */
        public int AddSpectrumTable(float[] values)
        {
            int index = _spectrumData.Count / (int)SpectrumTables.Count;
            _spectrumData.AddRange(values);


            return index;
        }

        /**
         * <summary>
         * Appends a lamp's lines to the line buffer.
         * </summary>
         * <param name="lines">The lines, or null for none.</param>
         * <returns>How many lines were added.</returns>
         */
        public int AddLines(Vector4[] lines)
        {
            if (lines == null)
                return 0;

            _lineData.AddRange(lines);
            return lines.Length;
        }

        /**
         * <summary>
         * A run of lines, as (center, sigma, peak, 0).
         * </summary>
         * <param name="start">The first line.</param>
         * <param name="count">How many lines.</param>
         * <returns>The lines.</returns>
         */
        public List<Vector4> LinesOf(int start, int count)
        {
            return _lineData.GetRange(start, count);
        }

        // the CPU twin of LinesAt
        public float LinesAt(GpuMaterial material, int lambda)
        {
            float value = 0f;
            for (int i = 0; i < material.LineCount; i++)
                value += LineSpectrum.Gaussian(_lineData[material.LineStart + i], lambda);


            return value;
        }

        // the CPU twin of TabulatedAt, reading the 5 nm values this rebuild appended
        public float TableAt(int table, int lambda)
        {
            float position = Mathf.Clamp((lambda - (int)SpectrumTables.FirstWavelength) / (float)(int)SpectrumTables.Step, 0f, (int)SpectrumTables.Count - 1);
            int row = Mathf.Min((int)position, (int)SpectrumTables.Count - 2);
            int start = table * (int)SpectrumTables.Count;


            return Mathf.Lerp(_spectrumData[start + row], _spectrumData[start + row + 1], position - row);
        }

        public void Upload()
        {
            // the spectrum buffer needs at least one value even when nothing is measured
            if (_spectrumData.Count == 0)
                _spectrumData.Add(0f);

            // and the line buffer at least one line
            if (_lineData.Count == 0)
                _lineData.Add(Vector4.zero);

            _spectrumTables.Upload(_spectrumData);
            _lines.Upload(_lineData);
        }

        public BufferHandle ImportSpectra(RenderGraph renderGraph)
        {
            return _spectrumTables.Import(renderGraph);
        }

        public BufferHandle ImportLines(RenderGraph renderGraph)
        {
            return _lines.Import(renderGraph);
        }

        public void Dispose()
        {
            _spectrumTables.Dispose();
            _lines.Dispose();
        }
    }
}
