using UnityEditor;

namespace SpectralPathTracer
{
    // shows a measured spectrum's curve and the color it gives under its fields
    [CustomEditor(typeof(MeasuredSpectrum))]
    public class MeasuredSpectrumEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var spectrum = (MeasuredSpectrum)target;
            if (spectrum.Curve == null || spectrum.Curve.length == 0)
                return;

            SpectrumPreview.Draw("As a reflectance under D65", spectrum.Evaluate, spectrum.ReflectanceRgb(), 1f);
            SpectrumPreview.Draw("As a light", spectrum.Evaluate, spectrum.EmissionRgb());
        }
    }
}
