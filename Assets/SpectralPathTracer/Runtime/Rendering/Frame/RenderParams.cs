using System;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Everything outside the scene that changes the rendered image so any change restarts the sums.
     * </summary>
     */
    public readonly struct RenderParams : IEquatable<RenderParams>
    {
        #region Properties

        public PinholeCamera Camera { get; }
        public Vector2Int RenderSize { get; }
        public Vector2Int OutputSize { get; }
        public int MaxBounces { get; }
        public bool PixelJitter { get; }
        public bool RussianRoulette { get; }
        public bool Spectral { get; }
        public bool SplitScreen { get; }
        public float LockedWavelength { get; } // nm, or 0 while spectral paths draw random wavelengths
        public bool StratifyWavelengths { get; }
        public Upsampling Upsampling { get; }
        public LightSelection LightSelection { get; }
        public Strategy Strategy { get; }
        public Vector2Int StrategyView { get; } // s and t of the strategy shown, or 0 and 0 for all
        public bool StrategyViewWeighted { get; }
        public int MaxLightVertices { get; }
        public Aov Aov { get; }
        public Vector2 DepthRange { get; }
        public int NoiseDimension { get; }
        public PulseGate Pulse { get; } // the time window light is gathered from, or off

        /**
         * <summary>
         * The output resolution divided by the render resolution, per axis.
         * </summary>
         */
        public Vector2 OutputScale => new Vector2((float)OutputSize.x / RenderSize.x, (float)OutputSize.y / RenderSize.y);

        /**
         * <summary>
         * Whether each wave traces light paths before its camera paths.
         * </summary>
         */
        public bool LightPaths => Strategy != Strategy.PathTracing;

        /**
         * <summary>
         * Whether the image comes from light paths alone.
         * </summary>
         */
        public bool LightTracing => Strategy == Strategy.LightTracing;

        /**
         * <summary>
         * Whether camera paths, next-event estimation and light paths share each path's light by MIS.
         * </summary>
         */
        public bool Mis => Strategy == Strategy.Mis;

        /**
         * <summary>
         * The share of the image camera paths' radiance gets.
         * </summary>
         */
        public float CameraWeight => Strategy == Strategy.Average ? 0.5f : 1f;

        /**
         * <summary>
         * The share of the image light paths' splats get.
         * </summary>
         */
        public float LightWeight => Strategy == Strategy.Average ? 0.5f : 1f;

        #endregion

        private RenderParams(PinholeCamera camera, Vector2Int renderSize, Vector2Int outputSize, int maxBounces, bool pixelJitter, bool russianRoulette, bool spectral, bool splitScreen, float lockedWavelength, bool stratifyWavelengths, Upsampling upsampling, LightSelection lightSelection, Strategy strategy, Vector2Int strategyView, bool strategyViewWeighted, int maxLightVertices, Aov aov, Vector2 depthRange, int noiseDimension, PulseGate pulse)
        {
            Camera = camera;
            RenderSize = renderSize;
            OutputSize = outputSize;
            MaxBounces = maxBounces;
            PixelJitter = pixelJitter;
            RussianRoulette = russianRoulette;
            Spectral = spectral;
            SplitScreen = splitScreen;
            LockedWavelength = lockedWavelength;
            StratifyWavelengths = stratifyWavelengths;
            Upsampling = upsampling;
            LightSelection = lightSelection;
            Strategy = pulse.On ? Strategy.LightTracing : strategy; // only light paths carry their time from the lamp
            StrategyView = Strategy == Strategy.Mis ? strategyView : Vector2Int.zero; // only MIS runs every strategy
            StrategyViewWeighted = strategyViewWeighted;
            MaxLightVertices = Strategy == Strategy.Mis ? maxBounces : maxLightVertices; // MIS needs both sides to reach the same paths
            Aov = aov;
            DepthRange = depthRange;
            NoiseDimension = noiseDimension;
            Pulse = pulse;
        }

        /**
         * <summary>
         * Gathers this frame's parameters from the settings and the camera.
         * </summary>
         * <param name="settings">The path tracer settings.</param>
         * <param name="aovSettings">Which AOV to show, and how.</param>
         * <param name="camera">This frame's camera.</param>
         * <param name="isPlaying">Whether the Editor is in Play Mode.</param>
         * <param name="spectral">Whether to render in spectral mode.</param>
         * <param name="splitScreen">Whether to render both modes side by side.</param>
         * <param name="lockedWavelength">The wavelength spectral paths are locked to in nm, or 0.</param>
         * <returns>The parameters to render with.</returns>
         */
        public static RenderParams From(PathTracerSettings settings, AovSettings aovSettings, PinholeCamera camera, bool isPlaying, bool spectral, bool splitScreen, float lockedWavelength)
        {
            var depthRange = new Vector2(aovSettings.DepthNear, aovSettings.DepthFar);
            Strategy strategy = PathTracerOverrides.Strategy ?? settings.Strategy;
            Vector2Int view = PathTracerOverrides.StrategyView ?? (settings.ShowOneStrategy ? new Vector2Int(settings.ViewLightVertices, settings.ViewCameraVertices) : Vector2Int.zero);
            bool viewWeighted = PathTracerOverrides.StrategyViewWeighted ?? settings.ViewWeighted;
            PulseGate pulse = LightPulse.Active != null ? LightPulse.Active.Gate : PulseGate.Off;


            return new RenderParams(camera, settings.RenderResolutionFor(isPlaying), settings.OutputResolution, settings.MaxBounces, settings.PixelJitter, settings.RussianRoulette, spectral, splitScreen, lockedWavelength, settings.StratifyWavelengths, settings.Upsampling, settings.LightSelection, strategy, view, viewWeighted, settings.MaxLightVertices, aovSettings.Aov, depthRange, aovSettings.NoiseDimension, pulse);
        }

        public bool Equals(RenderParams other)
        {
            return Camera.CameraToWorld == other.Camera.CameraToWorld
                && Camera.TanHalfFov == other.Camera.TanHalfFov
                && Camera.AspectRatio == other.Camera.AspectRatio
                && RenderSize == other.RenderSize
                && OutputSize == other.OutputSize
                && MaxBounces == other.MaxBounces
                && PixelJitter == other.PixelJitter
                && RussianRoulette == other.RussianRoulette
                && Spectral == other.Spectral
                && SplitScreen == other.SplitScreen
                && LockedWavelength == other.LockedWavelength
                && StratifyWavelengths == other.StratifyWavelengths
                && Upsampling == other.Upsampling
                && LightSelection == other.LightSelection
                && Strategy == other.Strategy
                && StrategyView == other.StrategyView
                && StrategyViewWeighted == other.StrategyViewWeighted
                && MaxLightVertices == other.MaxLightVertices
                && Aov == other.Aov
                && DepthRange == other.DepthRange
                && NoiseDimension == other.NoiseDimension
                && Pulse.Equals(other.Pulse);
        }

        public override bool Equals(object obj)
        {
            return obj is RenderParams other && Equals(other);
        }

        public override int GetHashCode()
        {
            // a hash may skip fields since equal params still match
            return HashCode.Combine(Camera.CameraToWorld, RenderSize, MaxBounces, Aov);
        }
    }
}
