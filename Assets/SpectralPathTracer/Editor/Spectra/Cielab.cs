using UnityEngine;

namespace SpectralPathTracer
{
    // CIELAB, where equal distances look like roughly equal color differences
    public static class Cielab
    {
        #region Constants

        private const float LabDelta = 6f / 29f; // cube root is basically linear below this

        #endregion

        /**
         * <summary>
         * Converts XYZ to CIELAB relative to a white.
         * </summary>
         * <param name="xyz">The color in XYZ.</param>
         * <param name="white">The white the color is measured against.</param>
         * <returns>The color in CIELAB.</returns>
         */
        public static Vector3 FromXyz(Vector3 xyz, Vector3 white)
        {
            return FromXyz(xyz, white, out _);
        }

        /**
         * <summary>
         * Converts XYZ to CIELAB relative to a white, with its derivative.
         * </summary>
         * <param name="xyz">The color in XYZ.</param>
         * <param name="white">The white the color is measured against.</param>
         * <param name="labByXyz">d lab / d xyz, rows L a b and columns X Y Z.</param>
         * <returns>The color in CIELAB.</returns>
         */
        public static Vector3 FromXyz(Vector3 xyz, Vector3 white, out Matrix4x4 labByXyz)
        {
            Vector3 f = Vector3.zero, slope = Vector3.zero;
            for (int axis = 0; axis < 3; axis++)
            {
                float t = xyz[axis] / white[axis];

                // a cube root for most colors and a straight line near black where the root gets too steep to handle
                // we do this because the exact cube root stops being differentiable at zero which makes the jacobian blow up for black
                if (t > LabDelta * LabDelta * LabDelta)
                {
                    f[axis] = Mathf.Pow(t, 1f / 3f);
                    slope[axis] = 1f / (3f * f[axis] * f[axis] * white[axis]);
                }
                else
                {
                    f[axis] = t / (3f * LabDelta * LabDelta) + 4f / 29f;
                    slope[axis] = 1f / (3f * LabDelta * LabDelta * white[axis]);
                }
            }

            // L follows Y alone, a compares X with Y, b compares Y with Z
            labByXyz = new Matrix4x4
            {
                m00 = 0f,                  m01 = 116f * slope.y,     m02 = 0f,
                m10 = 500f * slope.x,      m11 = -500f * slope.y,    m12 = 0f,
                m20 = 0f,                  m21 = 200f * slope.y,     m22 = -200f * slope.z,

                m33 = 1f
            };


            return new Vector3(116f * f.y - 16f, 500f * (f.x - f.y), 200f * (f.y - f.z));
        }
    }
}
