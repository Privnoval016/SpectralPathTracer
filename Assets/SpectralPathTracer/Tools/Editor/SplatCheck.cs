using System;
using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    // known amounts splatted onto four pixels so a quarter million threads collide on each
    public static class SplatCheck
    {
        private const string ShaderPath = "Assets/SpectralPathTracer/Shaders/Wavefront/Splat.compute";
        private const int Splats = 1000000; // threads in each run
        private const int Pixels = 4; // few pixels so every add collides
        private const int GroupSize = 64; // numthreads in Splat.compute

        private const float Scale = 1024f; // SPLAT_SCALE in Splat.hlsl
        private const float Fraction = 0.37f; // SplatTest's multiplier for fractional steps
        private const double MaxSigmas = 5.0; // how far a sum may stray from its expected value

        [MenuItem("Tools/Spectral Path Tracer/Splat Check")]
        public static void Run()
        {
            var shader = AssetDatabase.LoadAssetAtPath<ComputeShader>(ShaderPath);
            if (shader == null)
            {
                Debug.LogError($"Splat FAIL: no shader at {ShaderPath}");
                return;
            }

            ReportExact(Dispatch(shader, true));


            uint[] first = Dispatch(shader, false);
            uint[] second = Dispatch(shader, false);

            ReportFractional(first);
            ReportRepeatable(first, second);
        }

        /**
         * <summary>
         * Runs the test kernel once into a zeroed buffer and reads it back.
         * </summary>
         * <param name="shader">The splat compute shader.</param>
         * <param name="exact">Whether every splat is a whole number of steps.</param>
         * <returns>The four pixels' sums.</returns>
         */
        private static uint[] Dispatch(ComputeShader shader, bool exact)
        {
            int kernel = shader.FindKernel("SplatTest");
            var splats = new GraphicsBuffer(GraphicsBuffer.Target.Raw, Pixels * 3, sizeof(uint));
            splats.SetData(new uint[Pixels * 3]);

            shader.SetBuffer(kernel, ShaderIDs.SplatsID, splats);
            shader.SetInt("_TestSplats", Splats);
            shader.SetInt("_TestExact", exact ? 1 : 0);
            shader.Dispatch(kernel, (Splats + GroupSize - 1) / GroupSize, 1, 1);

            var result = new uint[Pixels * 3];
            splats.GetData(result); // waits for the GPU
            splats.Release();


            return result;
        }

        /**
         * <summary>
         * Whole steps never round so every pixel's sum must match the CPU's exactly.
         * </summary>
         * <param name="result">The read back buffer.</param>
         */
        private static void ReportExact(uint[] result)
        {
            for (int pixel = 0; pixel < Pixels; pixel++)
            {
                long expected = 0;
                for (int id = pixel; id < Splats; id += Pixels)
                    expected += id % 13 + 1;


                for (int channel = 0; channel < 3; channel++)
                {
                    long got = result[pixel * 3 + channel];
                    bool pass = got == expected;
                    Log(pass, $"whole steps, pixel {pixel} channel {channel}: {got} against {expected}");
                }
            }
        }

        /**
         * <summary>
         * Fractional steps round at random so each sum strays by a known noise.
         * </summary>
         * <param name="result">The read back buffer.</param>
         */
        private static void ReportFractional(uint[] result)
        {
            for (int pixel = 0; pixel < Pixels; pixel++)
            {
                double expected = 0.0;
                double variance = 0.0;
                for (int id = pixel; id < Splats; id += Pixels)
                {
                    float steps = (float)((float)(id % 13 + 1) * Fraction / Scale) * Scale; // the GPU's float steps on the way in and out
                    double fraction = steps - Mathf.Floor(steps);
                    expected += steps;

                    // rounding up with probability f is just a coin flip with variance f(1 - f)
                    variance += fraction * (1.0 - fraction);
                }

                double sigma = Math.Sqrt(variance);
                for (int channel = 0; channel < 3; channel++)
                {
                    double off = result[pixel * 3 + channel] - expected;
                    bool pass = Math.Abs(off) <= MaxSigmas * sigma;
                    Log(pass, $"fractional steps, pixel {pixel} channel {channel}: off by {off:F1} steps of {expected:F0}, {off / sigma:F2} sigma (sigma {sigma:F1})");
                }
            }
        }

        /**
         * <summary>
         * Integer adds give the same sum in any order so two runs must agree bit for bit.
         * </summary>
         * <param name="first">The first run's buffer.</param>
         * <param name="second">The second run's buffer.</param>
         */
        private static void ReportRepeatable(uint[] first, uint[] second)
        {
            int differing = 0;
            for (int i = 0; i < first.Length; i++)
            {
                if (first[i] != second[i])
                    differing++;
            }


            Log(differing == 0, $"two runs identical: {differing} of {first.Length} values differ");
        }

        /**
         * <summary>
         * Logs one result as an error when it fails.
         * </summary>
         * <param name="pass">Whether the check passed.</param>
         * <param name="message">What was checked and what came out.</param>
         */
        private static void Log(bool pass, string message)
        {
            if (pass)
                Debug.Log($"Splat PASS: {message}");
            else
                Debug.LogError($"Splat FAIL: {message}");
        }
    }
}
