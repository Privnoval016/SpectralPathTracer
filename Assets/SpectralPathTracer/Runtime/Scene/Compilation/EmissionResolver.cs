using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Turns a material's or an emitter's light into a color and, when it has one, a table or lines.
     * </summary>
     */
    public static class EmissionResolver
    {
        /**
         * <summary>
         * A material's emission as a color and, for a measured spectrum, a table.
         * </summary>
         * <param name="material">The material.</param>
         * <returns>The linear sRGB color, and the table for a measured spectrum.</returns>
         */
        public static ResolvedEmission MaterialEmission(SpectralMaterial material)
        {
            float strength = material.EmissionStrength;
            if (material.EmissionSpectrum != null)
                return new ResolvedEmission(material.EmissionSpectrum.EmissionRgb() * strength, material.EmissionSpectrum.Resample(material.EmissionSpectrum.EmissionNormalization() * strength));

            Color linear = material.EmissionColor.linear * strength;


            return new ResolvedEmission(new Vector3(linear.r, linear.g, linear.b));
        }

        /**
         * <summary>
         * An emitter's emission as a color and, for a measured spectrum, a table.
         * </summary>
         * <param name="emitter">The emitter.</param>
         * <returns>The linear sRGB color, and the table or lines when the spectrum has them.</returns>
         */
        public static ResolvedEmission EmitterEmission(Emitter emitter)
        {
            float strength = emitter.Strength;
            switch (emitter.Kind)
            {
                case EmissionKind.Blackbody:
                    return new ResolvedEmission(Blackbody.Rgb(emitter.Temperature) * strength, Blackbody.Resample(emitter.Temperature, strength));

                case EmissionKind.Measured when emitter.Spectrum != null:
                    return new ResolvedEmission(emitter.Spectrum.EmissionRgb() * strength, emitter.Spectrum.Resample(emitter.Spectrum.EmissionNormalization() * strength));

                case EmissionKind.Lines when emitter.Lines != null && emitter.Lines.Lines.Count > 0:
                    return new ResolvedEmission(emitter.Lines.EmissionRgb() * strength, lines: emitter.Lines.GpuLines(emitter.Lines.EmissionNormalization() * strength));

                default:
                {
                    // the color scaled to Y = 1 first, so strength means the same thing for every kind
                    Color linear = emitter.Color.linear;
                    var rgb = new Vector3(linear.r, linear.g, linear.b);
                    float y = Cie.LinearSrgbToXyz(rgb).y;


                    return new ResolvedEmission(y > 0f ? rgb / y * strength : Vector3.zero);
                }
            }
        }
    }
}
