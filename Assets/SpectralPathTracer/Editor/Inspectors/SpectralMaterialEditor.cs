using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    // shows the spectra a material renders with under its fields
    [CustomEditor(typeof(SpectralMaterial))]
    public class SpectralMaterialEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var material = (SpectralMaterial)target;
            if (material.ReflectanceSpectrum != null)
            {
                MeasuredSpectrum measured = material.ReflectanceSpectrum;
                SpectrumPreview.Draw("Reflectance (measured)", measured.Evaluate, measured.ReflectanceRgb(), 1f);
            }
            else
            {
                // the sigmoid the renderer fits to the albedo
                Color linear = material.Albedo.linear;
                var rgb = new Vector3(linear.r, linear.g, linear.b);
                Vector4 spectrum = SpectrumPreview.SigmoidTable?.Reflectance(rgb) ?? Vector4.zero;
                SpectrumPreview.Draw("Reflectance (fitted)", lambda => SigmoidSpectrum.EvaluateScaled(spectrum, lambda), rgb, 1f);
            }

            if (material.EmissionStrength <= 0f)
                return;

            ResolvedEmission emission = EmissionResolver.MaterialEmission(material);
            SpectrumPreview.Draw("Emission", lambda => emission.At(lambda, SpectrumPreview.SigmoidTable), emission.Rgb);
        }
    }
}
