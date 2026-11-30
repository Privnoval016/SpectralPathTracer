using System.Collections.Generic;
using UnityEngine;

namespace SpectralPathTracer
{
    // the reflectances and the lamp a set of metamers is built from
    [CreateAssetMenu(fileName = "Metamers", menuName = "Spectral Path Tracer/Metamer Recipe")]
    public class MetamerRecipe : ScriptableObject
    {
        #region Inspector Fields

        [field: Tooltip("The lamp the metamers should look as different as possible under.")]
        [field: SerializeField] public MeasuredSpectrum Lamp { get; private set; }

        [field: Tooltip("The reflectances to build a metamer of, each matching its own under D65.")]
        [field: SerializeField] public List<MeasuredSpectrum> Originals { get; private set; } = new List<MeasuredSpectrum>();

        [field: Tooltip("How wide a blur in nm keeps the metamers smooth like real paints.")]
        [field: Min(0f)]
        [field: SerializeField] public float Smoothing { get; private set; } = 20f;

        #endregion
    }
}
