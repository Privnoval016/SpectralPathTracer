using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Every value that stays the same for a whole frame, uploaded once into one constant buffer.
     * </summary>
     */
    [GenerateHLSL(needAccessors: false, generateCBuffer: true)]
    [StructLayout(LayoutKind.Sequential)]
    public struct FrameConstants
    {
        // names match the shader uniforms, each group of fields fills one 16 byte register
        public Matrix4x4 _CameraToWorld; // bytes 0 to 63 (four registers)

        public float _TanHalfFov; // 64
        public float _AspectRatio; // 68
        public Vector2 _OutputScale; // 72 to 79

        // float4 because Metal pads a float3 to 16 bytes and shifts every field after it (thanks metal)
        public Vector4 _SkyZenithColor; // 80 to 95
        public Vector4 _SkyHorizonColor; // 96 to 111
        public Vector4 _SkyGroundColor; // 112 to 127

        public Vector2 _DepthRange; // 128 to 135
        public uint _MaxBounces; // 136
        public uint _Aov; // 140

        public uint _NoiseDimension; // 144
        public uint _PixelJitter; // 148
        public uint _RussianRoulette; // 152
        public uint _ApplyExposure; // 156

        public float _ExposureScale; // 160
        public uint _ShowGrayRamp; // 164
        public uint _ShowSpectrumStrip; // 168
        public uint _AccumulatesXyz; // 172

        // the same sky as sigmoid coefficients in xyz and a scale in w, for spectral mode
        public Vector4 _SkyZenithSpectrum; // 176 to 191
        public Vector4 _SkyHorizonSpectrum; // 192 to 207
        public Vector4 _SkyGroundSpectrum; // 208 to 223

        public float _SplitPosition; // 224
        public uint _SplitScreen; // 228, 0 off, 1 for a vertical divider and 2 for a horizontal one
        public float _LockedWavelength; // 232, nm, or 0 while spectral paths draw random wavelengths
        public uint _StratifyWavelengths; // 236, 1 to spread each pixel's wavelength draws evenly over its samples

        public uint _Upsampling; // 240, Upsampling: how linear sRGB colors become spectra
        public uint _LightSelection; // 244, LightSelection: how next-event estimation picks a light
        public uint _ProbePixel; // 248, the pixel the path inspector records, or 0xFFFFFFFF for none
        public uint _MaxLightVertices; // 252, how many vertices each light path stores

        public uint _Mis; // 256, 1 when Strategy MIS weights every strategy's light
        public uint _ViewLightVertices; // 260, s of the one strategy shown
        public uint _ViewCameraVertices; // 264, t of the one strategy shown, or 0 to show every strategy
        public uint _ViewWeighted; // 268, 1 to keep the shown strategy's MIS weight

        public uint _Pulse; // 272, 1 to gather only light arriving within the pulse's window
        public float _PulseElapsed; // 276, meters light travels in air since the pulse
        public float _PulseWindow; // 280, meters of travel gathered around it
        public uint _PulseAtCamera; // 284, 1 to count the last leg to the camera

        public float _EnvironmentStrength; // 288, the sky photo's brightness, 0 when the sky has no photo
        public float _EnvironmentRotation; // 292, radians the photo turns around the up axis
        public float _EnvironmentPick; // 296, the chance next-event estimation aims at the photo instead of a lamp
        public float _EnvironmentPadding0; // 300

        // size = 304, a multiple of 16

        /**
         * <summary>
         * Packs this frame's values into the layout the shaders read.
         * </summary>
         * <param name="renderParams">This frame's parameters.</param>
         * <param name="sky">The compiled sky, in colors and spectra.</param>
         * <param name="environmentPick">The sky photo's share of next-event picks.</param>
         * <param name="settings">The settings that carry exposure, overlays and the split axis.</param>
         * <param name="splitPosition">Where the split divider sits, with any override applied.</param>
         * <param name="probePixel">The pixel the path inspector records, or 0xFFFFFFFF for none.</param>
         * <returns>This frame's constants.</returns>
         */
        public static FrameConstants From(in RenderParams renderParams, SceneSky sky, float environmentPick, PathTracerSettings settings, float splitPosition, uint probePixel)
        {
            return new FrameConstants
            {
                _CameraToWorld = renderParams.Camera.CameraToWorld,
                _TanHalfFov = renderParams.Camera.TanHalfFov,
                _AspectRatio = renderParams.Camera.AspectRatio,
                _OutputScale = renderParams.OutputScale,

                _SkyZenithColor = sky.Colors.Zenith.linear,
                _SkyHorizonColor = sky.Colors.Horizon.linear,
                _SkyGroundColor = sky.Colors.Ground.linear,

                _SkyZenithSpectrum = sky.ZenithSpectrum,
                _SkyHorizonSpectrum = sky.HorizonSpectrum,
                _SkyGroundSpectrum = sky.GroundSpectrum,

                _MaxBounces = (uint)renderParams.MaxBounces,
                _PixelJitter = renderParams.PixelJitter ? 1u : 0u,
                _RussianRoulette = renderParams.RussianRoulette ? 1u : 0u,

                _Aov = (uint)renderParams.Aov,
                _DepthRange = renderParams.DepthRange,
                _NoiseDimension = (uint)renderParams.NoiseDimension,

                _ExposureScale = Mathf.Pow(2f, settings.Exposure),
                _ApplyExposure = renderParams.Aov == Aov.None ? 1u : 0u, // AOVs are data with fixed encodings so they skip exposure
                _ShowGrayRamp = settings.ShowGrayRamp ? 1u : 0u,
                _ShowSpectrumStrip = settings.ShowSpectrumStrip ? 1u : 0u,
                _AccumulatesXyz = renderParams.Spectral && !renderParams.SplitScreen && renderParams.Aov == Aov.None && renderParams.LockedWavelength == 0f ? 1u : 0u, // aovs stay as they are

                _SplitPosition = splitPosition,
                _SplitScreen = !renderParams.SplitScreen ? 0u : settings.SplitAxis == SplitAxis.Horizontal ? 2u : 1u,

                // only set while a spectral image is drawn so Display can tell the locked image by it
                _LockedWavelength = renderParams.Spectral || renderParams.SplitScreen ? renderParams.LockedWavelength : 0f,
                _StratifyWavelengths = renderParams.StratifyWavelengths ? 1u : 0u,
                _Upsampling = (uint)renderParams.Upsampling,
                _LightSelection = (uint)renderParams.LightSelection,
                _ProbePixel = probePixel,
                _MaxLightVertices = (uint)renderParams.MaxLightVertices,
                _Mis = renderParams.Mis ? 1u : 0u,
                _ViewLightVertices = (uint)renderParams.StrategyView.x,
                _ViewCameraVertices = (uint)renderParams.StrategyView.y,
                _ViewWeighted = renderParams.StrategyViewWeighted ? 1u : 0u,
                _Pulse = renderParams.Pulse.On ? 1u : 0u,
                _PulseElapsed = renderParams.Pulse.Elapsed,
                _PulseWindow = renderParams.Pulse.Window,
                _PulseAtCamera = renderParams.Pulse.AtCamera ? 1u : 0u,
                _EnvironmentStrength = sky.Environment.On ? sky.EnvironmentStrength : 0f,
                _EnvironmentRotation = sky.EnvironmentRotation * Mathf.Deg2Rad,
                _EnvironmentPick = environmentPick
            };
        }
    }
}
