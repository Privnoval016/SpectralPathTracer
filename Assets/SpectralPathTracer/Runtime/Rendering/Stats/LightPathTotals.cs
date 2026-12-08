using System;
using Unity.Collections;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Light path counts and throughputs added up since the sums last restarted, for the light furnace check.
     * </summary>
     */
    public static class LightPathTotals
    {
        #region Constants

        private const float SplatScale = 1024f; // SPLAT_SCALE in Splat.hlsl

        #endregion

        #region Private Fields

        private static readonly double[] Sums = new double[LivePathStats.MaxDepths * 3];

        #endregion

        #region Properties

        public static double StartedPaths { get; private set; }
        public static float ScenePower { get; private set; } // what the starting throughputs should average to in RGB
        public static int MaxVertices { get; private set; }
        public static bool Spectral { get; private set; }

        #endregion

        /**
         * <summary>
         * The average throughput reaching a depth over every light path started, counting ended ones as 0.
         * </summary>
         * <param name="depth">0 for the start, then each vertex from 1.</param>
         * <returns>The mean of lanes 0 to 2.</returns>
         */
        public static Vector3 MeanThroughput(int depth)
        {
            if (StartedPaths == 0.0)
                return Vector3.zero;

            int i = depth * 3;
            return new Vector3((float)(Sums[i] / StartedPaths), (float)(Sums[i + 1] / StartedPaths), (float)(Sums[i + 2] / StartedPaths));
        }

        internal static void Reset(float scenePower, int maxVertices, bool spectral)
        {
            Array.Clear(Sums, 0, Sums.Length);
            StartedPaths = 0.0;
            ScenePower = scenePower;
            MaxVertices = maxVertices;
            Spectral = spectral;
        }

        internal static void AddCounts(NativeArray<uint> counts)
        {
            StartedPaths += counts[0];
        }

        internal static void AddSums(NativeArray<uint> steps)
        {
            for (int i = 0; i < Sums.Length; i++)
                Sums[i] += steps[i] / SplatScale;
        }
    }
}
