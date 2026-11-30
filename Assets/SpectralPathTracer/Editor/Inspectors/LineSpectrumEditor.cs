using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    // shows a lamp's lines and the color they give under its fields
    [CustomEditor(typeof(LineSpectrum))]
    public class LineSpectrumEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var lamp = (LineSpectrum)target;
            if (lamp.Lines.Count == 0)
                return;

            Vector4[] lines = lamp.GpuLines();
            SpectrumPreview.Draw("Lines", lambda => lines.Sum(line => LineSpectrum.Gaussian(line, lambda)), lamp.EmissionRgb(), 0f, lines.Select(line => line.x));
        }
    }
}
