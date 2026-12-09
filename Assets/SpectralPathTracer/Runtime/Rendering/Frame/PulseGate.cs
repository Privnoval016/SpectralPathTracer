using System;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * The window of time a frame gathers light from, after a pulse every lamp emits at once.
     * </summary>
     */
    public readonly struct PulseGate : IEquatable<PulseGate>
    {
        #region Properties

        public static PulseGate Off => new PulseGate(false, 0f, 0f, false);

        public bool On { get; }
        public float Elapsed { get; } // meters light travels in air since the pulse
        public float Window { get; } // meters of travel gathered around Elapsed
        public bool AtCamera { get; } // count the last leg to the camera too

        #endregion

        public PulseGate(bool on, float elapsed, float window, bool atCamera)
        {
            On = on;
            Elapsed = elapsed;
            Window = window;
            AtCamera = atCamera;
        }

        public bool Equals(PulseGate other)
        {
            return On == other.On && Elapsed == other.Elapsed && Window == other.Window && AtCamera == other.AtCamera;
        }

        public override bool Equals(object obj)
        {
            return obj is PulseGate other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(On, Elapsed, Window, AtCamera);
        }
    }
}
