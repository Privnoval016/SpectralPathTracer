using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    // builds a recipe's metamers into a CSV beside it and imports them as measured spectra
    [CustomEditor(typeof(MetamerRecipe))]
    public class MetamerRecipeEditor : Editor
    {
        #region Private Fields

        private readonly List<string> _results = new List<string>();

        #endregion

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var recipe = (MetamerRecipe)target;
            using (new EditorGUI.DisabledScope(recipe.Lamp == null || recipe.Originals.Count == 0))
            {
                if (GUILayout.Button("Build Metamers"))
                    Build(recipe);
            }

            foreach (string result in _results)
                EditorGUILayout.LabelField(result);
        }

        #region Helpers

        private void Build(MetamerRecipe recipe)
        {
            _results.Clear();
            var columns = new List<float[]>();

            foreach (MeasuredSpectrum original in recipe.Originals)
            {
                float[] metamer = Metamers.Build(original, recipe.Lamp, recipe.Smoothing);
                float[] reflectance = Metamers.Sample(original.Evaluate);
                columns.Add(metamer);

                float underLamp = Metamers.DeltaE(reflectance, metamer, recipe.Lamp.Evaluate);
                float underDaylight = Metamers.DeltaE(reflectance, metamer, Cie.D65At);
                _results.Add($"{original.name}: dE {underLamp:F1} under {recipe.Lamp.name}, {underDaylight:F4} under D65");
            }

            string csvPath = Path.ChangeExtension(AssetDatabase.GetAssetPath(recipe), ".csv");
            File.WriteAllText(csvPath, Csv(recipe.Originals, columns));
            AssetDatabase.ImportAsset(csvPath);


            MeasuredSpectrumImporter.Import(csvPath);
        }

        private static string Csv(List<MeasuredSpectrum> originals, List<float[]> columns)
        {
            var csv = new StringBuilder("nm");
            foreach (MeasuredSpectrum original in originals)
                csv.Append(',').Append(original.name);

            csv.Append('\n');
            for (int i = 0; i < Metamers.Count; i++)
            {
                csv.Append(Metamers.FirstWavelength + i * Metamers.Step);
                foreach (float[] column in columns)
                    csv.Append(',').Append(column[i].ToString("F6", CultureInfo.InvariantCulture)); // invariant since the importer always reads a decimal point

                csv.Append('\n');
            }


            return csv.ToString();
        }

        #endregion
    }
}
