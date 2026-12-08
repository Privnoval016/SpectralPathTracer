using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    // every surface in the light furnace keeps half the light so each vertex receives half of what the one before did
    public static class LightFurnaceCheck
    {
        private const string SceneName = "LightFurnace";
        private const float SurfaceAlbedo = 0.5f; // the walls' and the lamp's linear albedo
        private const float Tolerance = 0.01f; // relative, far above the noise of millions of paths

        [MenuItem("Tools/Spectral Path Tracer/Light Furnace Check")]
        public static void Run()
        {
            if (LightPathTotals.StartedPaths == 0.0)
            {
                Debug.LogError("Light Furnace FAIL: no light paths yet, turn on Light Paths and let the furnace render");
                return;
            }

            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != SceneName)
                Debug.LogWarning($"Light Furnace: the expectations only hold in {SceneName}.unity");

            float start = Mean(LightPathTotals.MeanThroughput(0));

            // spectral lanes carry their own wavelength's emission so only RGB starts at the lamps' power itself
            if (!LightPathTotals.Spectral)
                Report("mean starting throughput over the lamps' power", start / LightPathTotals.ScenePower, 1f);


            for (int depth = 1; depth <= LightPathTotals.MaxVertices; depth++)
                Report($"vertex {depth} over the start", Mean(LightPathTotals.MeanThroughput(depth)) / start, Mathf.Pow(SurfaceAlbedo, depth - 1));

            string mode = LightPathTotals.Spectral ? "spectral" : "RGB";
            Debug.Log($"Light Furnace: {LightPathTotals.StartedPaths:N0} light paths ({mode}), lamps' power {LightPathTotals.ScenePower:F4}, mean start {start:F4}");
        }

        /**
         * <summary>
         * The mean of lanes 0 to 2.
         * </summary>
         * <param name="lanes">The three lanes.</param>
         * <returns>Their mean.</returns>
         */
        private static float Mean(Vector3 lanes)
        {
            return (lanes.x + lanes.y + lanes.z) / 3f;
        }

        /**
         * <summary>
         * Logs one ratio as a pass or, when it's off by more than the tolerance, an error.
         * </summary>
         * <param name="label">What was measured.</param>
         * <param name="measured">The measured ratio.</param>
         * <param name="expected">The ratio it should be.</param>
         */
        private static void Report(string label, float measured, float expected)
        {
            float off = Mathf.Abs(measured / expected - 1f);
            string message = $"{label}: {measured:F5} against {expected:F5}, off by {off * 100f:F3}%";

            if (off <= Tolerance)
                Debug.Log($"Light Furnace PASS: {message}");
            else
                Debug.LogError($"Light Furnace FAIL: {message}");
        }
    }
}
