using UnityEngine;

namespace SpectralPathTracer
{
    // Smits' (1999) RGB to spectrum method, as tabulated in pbrt-v3 (BSD license, Copyright 1998-2016 Matt Pharr,
    // Greg Humphreys and Wenzel Jakob): seven reflectance basis spectra at 32 wavelengths from 380 to 720 nm
    public static class SmitsSpectra
    {
        #region Constants

        public const float FirstWavelength = 380f; // nm
        public const float LastWavelength = 720f; // nm, the ends hold beyond the table
        public const int Count = 32; // samples per basis, evenly spaced
        public const float ReflectanceScale = 0.94f; // pbrt's factor that keeps the white basis at or below 1

        #endregion

        public static readonly float[] White = // the shared floor of all three channels
        {
            1.061896f, 1.061502f, 1.061434f, 1.062271f, 1.062204f, 1.062506f, 1.062394f, 1.062471f,
            1.062505f, 1.062437f, 1.062069f, 1.061317f, 1.061033f, 1.061387f, 1.061422f, 1.062034f,
            1.062550f, 1.062432f, 1.062525f, 1.062428f, 1.062475f, 1.062554f, 1.062533f, 1.062392f,
            1.062365f, 1.062526f, 1.061228f, 1.059426f, 1.059981f, 1.060255f, 1.060126f, 1.060657f
        };

        public static readonly float[] Cyan = // green and blue together
        {
            1.041463f, 1.032866f, 1.012615f, 1.035046f, 1.007866f, 1.042228f, 1.044260f, 1.053524f,
            1.018078f, 1.044273f, 1.052936f, 1.053703f, 1.053390f, 1.053778f, 1.052709f, 1.053045f,
            1.055055f, 1.055367f, 1.045431f, 0.623490f, 0.180381f, -0.007630f, -0.000152f, -0.007510f,
            -0.002171f, 0.000659f, 0.012279f, -0.004467f, 0.017120f, 0.004921f, 0.005876f, 0.025259f
        };

        public static readonly float[] Magenta = // red and blue together
        {
            0.994221f, 0.989869f, 0.982937f, 0.996279f, 1.019896f, 1.016640f, 1.022091f, 0.996517f,
            1.009777f, 1.021542f, 0.640320f, 0.002501f, 0.006534f, 0.002833f, -0.000000f, -0.009059f,
            0.003394f, -0.003064f, 0.222039f, 0.631411f, 0.974810f, 0.972096f, 1.017377f, 0.998752f,
            0.947017f, 0.852586f, 0.948978f, 0.947519f, 0.995989f, 0.863014f, 0.891510f, 0.848665f
        };

        public static readonly float[] Yellow = // red and green together
        {
            0.005574f, -0.004798f, -0.005254f, -0.006457f, -0.005969f, -0.002184f, 0.016781f, 0.096096f,
            0.212174f, 0.361691f, 0.539610f, 0.744088f, 0.922096f, 1.046030f, 1.051382f, 1.051199f,
            1.051053f, 1.051740f, 1.051604f, 1.051194f, 1.051159f, 1.051661f, 1.051404f, 1.051594f,
            1.051146f, 1.051512f, 1.050887f, 1.050892f, 1.047749f, 1.049327f, 1.043596f, 1.039228f
        };

        public static readonly float[] Red = // red alone
        {
            0.165756f, 0.118464f, 0.124083f, 0.113713f, 0.078992f, 0.032206f, -0.010798f, 0.018052f,
            0.005341f, 0.013655f, -0.005956f, -0.001844f, -0.010572f, -0.002938f, -0.010790f, -0.008022f,
            -0.002267f, 0.007020f, -0.008153f, 0.607729f, 0.988316f, 0.993917f, 1.003934f, 0.992345f,
            0.999265f, 1.008462f, 0.983583f, 1.008502f, 0.974511f, 0.985433f, 0.934958f, 0.987139f
        };

        public static readonly float[] Green = // green alone
        {
            0.002649f, -0.005018f, -0.012547f, -0.009455f, -0.012526f, -0.007917f, -0.007996f, -0.009356f,
            0.065469f, 0.395729f, 0.752440f, 0.963765f, 0.998544f, 0.999930f, 0.999391f, 0.999944f,
            0.999391f, 0.999112f, 0.960196f, 0.631863f, 0.257974f, 0.009401f, -0.003080f, -0.004523f,
            -0.006893f, -0.009035f, -0.008591f, -0.008369f, -0.007869f, -0.000008f, 0.005430f, -0.002775f
        };

        public static readonly float[] Blue = // blue alone
        {
            0.992098f, 0.988764f, 0.995390f, 0.995293f, 0.991814f, 1.000258f, 0.999685f, 0.999881f,
            0.985040f, 0.790298f, 0.560822f, 0.331335f, 0.136924f, 0.018915f, -0.000005f, -0.000424f,
            -0.000419f, 0.001747f, 0.003800f, -0.000551f, -0.000044f, 0.007587f, 0.025796f, 0.038168f,
            0.049490f, 0.049596f, 0.049815f, 0.039841f, 0.030501f, 0.021243f, 0.006960f, 0.004173f
        };

        /**
         * <summary>
         * A reflectance spectrum for a linear sRGB color, built from the white basis plus the two bases its channels need.
         * </summary>
         * <param name="rgb">The linear sRGB color.</param>
         * <param name="lambda">The wavelength in nm.</param>
         * <returns>The reflectance at the wavelength.</returns>
         */
        public static float At(Vector3 rgb, float lambda)
        {
            float value;

            // the smallest channel is the white everyone shares, the middle one the secondary color, the rest the primary
            if (rgb.x <= rgb.y && rgb.x <= rgb.z)
                value = rgb.x * Basis(White, lambda) + (rgb.y <= rgb.z
                    ? (rgb.y - rgb.x) * Basis(Cyan, lambda) + (rgb.z - rgb.y) * Basis(Blue, lambda)
                    : (rgb.z - rgb.x) * Basis(Cyan, lambda) + (rgb.y - rgb.z) * Basis(Green, lambda));
            else if (rgb.y <= rgb.x && rgb.y <= rgb.z)
                value = rgb.y * Basis(White, lambda) + (rgb.x <= rgb.z
                    ? (rgb.x - rgb.y) * Basis(Magenta, lambda) + (rgb.z - rgb.x) * Basis(Blue, lambda)
                    : (rgb.z - rgb.y) * Basis(Magenta, lambda) + (rgb.x - rgb.z) * Basis(Red, lambda));
            else
                value = rgb.z * Basis(White, lambda) + (rgb.x <= rgb.y
                    ? (rgb.x - rgb.z) * Basis(Yellow, lambda) + (rgb.y - rgb.x) * Basis(Green, lambda)
                    : (rgb.y - rgb.z) * Basis(Yellow, lambda) + (rgb.x - rgb.y) * Basis(Red, lambda));


            return Mathf.Max(0f, value * ReflectanceScale);
        }

        #region Helpers

        // one basis between its evenly spaced samples, holding the ends
        private static float Basis(float[] basis, float lambda)
        {
            float position = Mathf.Clamp((lambda - FirstWavelength) / (LastWavelength - FirstWavelength) * (Count - 1), 0f, Count - 1);
            int row = Mathf.Min((int)position, Count - 2);


            return Mathf.Lerp(basis[row], basis[row + 1], position - row);
        }

        #endregion
    }
}
