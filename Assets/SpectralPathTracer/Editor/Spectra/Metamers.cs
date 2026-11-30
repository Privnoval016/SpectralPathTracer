using System;
using UnityEngine;

namespace SpectralPathTracer
{
    // builds reflectances that keep another one's color under D65 and change it as much as possible under a lamp
    public static class Metamers
    {
        #region Constants

        public const int FirstWavelength = 380; // the grid metamers are built on in nm where the lamps are measured
        public const int LastWavelength = 780; // the end of the grid, in nm
        public const int Step = 5; // nm between samples, the same as the GPU's tables
        public const int Count = (LastWavelength - FirstWavelength) / Step + 1; // 81 samples


        private const int Directions = 4096; // how many directions the search tries
        private const float GoldenAngle = 2.39996323f; // radians between neighbors on a Fibonacci sphere

        #endregion

        /**
         * <summary>
         * Builds the metamer of a reflectance that looks most different under a lamp.
         * </summary>
         * <param name="original">The reflectance to match under D65.</param>
         * <param name="lamp">The lamp to differ under.</param>
         * <param name="smoothing">The width in nm of the blur that keeps the metamer smooth.</param>
         * <returns>The metamer, one value per grid wavelength.</returns>
         */
        public static float[] Build(MeasuredSpectrum original, MeasuredSpectrum lamp, float smoothing)
        {
            float[] reflectance = Sample(original.Evaluate);
            Vector3[] daylight = Weights(Cie.D65At);
            Vector3[] lampWeights = Weights(lamp.Evaluate);

            Vector3[] basis = Smooth(lampWeights, smoothing); // a blur is linear so blurring the basis once blurs every black
            Matrix4x4 gramInverse = Gram(daylight).inverse;
            Vector3 originalLab = Lab(reflectance, lampWeights);

            float[] best = reflectance;
            float bestDeltaE = 0f;

            // each direction is a color change the lamp can see and the longest one that stays a real paint wins
            for (int n = 0; n < Directions; n++)
            {
                float[] black = MetamericBlack(basis, FibonacciDirection(n), daylight, gramInverse);
                float[] metamer = AddWithinBounds(reflectance, black);

                float deltaE = Vector3.Distance(originalLab, Lab(metamer, lampWeights));
                if (deltaE <= bestDeltaE)
                    continue;

                best = metamer;
                bestDeltaE = deltaE;
            }


            return best;
        }

        /**
         * <summary>
         * Measures how different two reflectances look under a light.
         * </summary>
         * <param name="a">The first reflectance on the grid.</param>
         * <param name="b">The second reflectance on the grid.</param>
         * <param name="light">The light's relative power at a wavelength in nm.</param>
         * <returns>The CIE 1976 color difference, white being a reflectance of 1.</returns>
         */
        public static float DeltaE(float[] a, float[] b, Func<float, float> light)
        {
            Vector3[] weights = Weights(light);
            return Vector3.Distance(Lab(a, weights), Lab(b, weights));
        }

        /**
         * <summary>
         * Samples a spectrum on the grid.
         * </summary>
         * <param name="spectrum">The spectrum's value at a wavelength in nm.</param>
         * <returns>One value per grid wavelength.</returns>
         */
        public static float[] Sample(Func<float, float> spectrum)
        {
            var values = new float[Count];
            for (int i = 0; i < Count; i++)
                values[i] = spectrum(FirstWavelength + i * Step);

            return values;
        }

        #region Helpers

        // the XYZ each grid sample adds per unit of reflectance
        private static Vector3[] Weights(Func<float, float> light)
        {
            var weights = new Vector3[Count];
            for (int lambda = Cie.FirstWavelength; lambda <= Cie.LastWavelength; lambda++)
            {
                Vector3 seen = light(lambda) * Cie.MatchingFunctions(lambda);

                // the renderer draws straight lines between samples and holds the ends so each nm is split the same way
                float position = Mathf.Clamp((lambda - FirstWavelength) / (float)Step, 0f, Count - 1);
                int sample = Mathf.Min((int)position, Count - 2);
                float t = position - sample;

                weights[sample] += (1f - t) * seen;
                weights[sample + 1] += t * seen;
            }

            float whiteY = 0f;
            foreach (Vector3 weight in weights)
                whiteY += weight.y;

            for (int i = 0; i < Count; i++)
                weights[i] /= whiteY; // a reflectance of 1 everywhere is white at Y = 1


            return weights;
        }

        private static Vector3 Xyz(float[] reflectance, Vector3[] weights)
        {
            Vector3 xyz = Vector3.zero;
            for (int i = 0; i < Count; i++)
                xyz += reflectance[i] * weights[i];

            return xyz;
        }

        private static Vector3 Lab(float[] reflectance, Vector3[] weights)
        {
            Vector3 xyz = Xyz(reflectance, weights);
            Vector3 white = Vector3.zero;
            foreach (Vector3 weight in weights)
                white += weight;

            float fx = LabCurve(xyz.x / white.x);
            float fy = LabCurve(xyz.y / white.y);
            float fz = LabCurve(xyz.z / white.z);


            return new Vector3(116f * fy - 16f, 500f * (fx - fy), 200f * (fy - fz));
        }

        // CIELAB's cube root with its straight segment near black
        private static float LabCurve(float t)
        {
            return t > 216f / 24389f ? Mathf.Pow(t, 1f / 3f) : (24389f / 27f * t + 16f) / 116f;
        }

        // A A^T for the 3 by N matrix whose columns are the weights
        private static Matrix4x4 Gram(Vector3[] weights)
        {
            var gram = new Matrix4x4();
            foreach (Vector3 w in weights)
                for (int row = 0; row < 3; row++)
                    for (int column = 0; column < 3; column++)
                        gram[row, column] += w[row] * w[column];

            gram[3, 3] = 1f; // keeps the unused corner out of the inverse


            return gram;
        }

        // b = p - A^T (A A^T)^-1 A p removes every part of p that D65 can see
        private static float[] MetamericBlack(Vector3[] basis, Vector3 direction, Vector3[] daylight, Matrix4x4 gramInverse)
        {
            var p = new float[Count];
            Vector3 seen = Vector3.zero;
            for (int i = 0; i < Count; i++)
            {
                p[i] = Vector3.Dot(basis[i], direction);
                seen += p[i] * daylight[i];
            }

            Vector3 c = gramInverse.MultiplyVector(seen);
            for (int i = 0; i < Count; i++)
                p[i] -= Vector3.Dot(daylight[i], c);


            return p;
        }

        // the largest step along the black that keeps every sample between 0 and 1 since no paint reflects outside that
        private static float[] AddWithinBounds(float[] reflectance, float[] black)
        {
            float step = float.MaxValue;
            for (int i = 0; i < Count; i++)
            {
                if (black[i] > 0f)
                    step = Mathf.Min(step, (1f - reflectance[i]) / black[i]);
                else if (black[i] < 0f)
                    step = Mathf.Min(step, -reflectance[i] / black[i]);
            }

            var metamer = new float[Count];
            for (int i = 0; i < Count; i++)
                metamer[i] = reflectance[i] + step * black[i];


            return metamer;
        }

        // a Gaussian blur along wavelength with a standard deviation of width nm
        private static Vector3[] Smooth(Vector3[] values, float width)
        {
            if (width <= 0f)
                return values;

            var smooth = new Vector3[Count];
            for (int i = 0; i < Count; i++)
            {
                float total = 0f;
                for (int j = 0; j < Count; j++)
                {
                    float distance = (i - j) * Step / width;
                    float weight = Mathf.Exp(-0.5f * distance * distance);

                    smooth[i] += weight * values[j];
                    total += weight;
                }

                smooth[i] /= total;
            }


            return smooth;
        }

        // evenly spread directions over the sphere so every color change gets tried
        private static Vector3 FibonacciDirection(int n)
        {
            float z = 1f - 2f * (n + 0.5f) / Directions;
            float radius = Mathf.Sqrt(1f - z * z);
            float angle = n * GoldenAngle;


            return new Vector3(radius * Mathf.Cos(angle), radius * Mathf.Sin(angle), z);
        }

        #endregion
    }
}
