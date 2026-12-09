using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Renders the path traced image into a render graph.
     * </summary>
     */
    public class PathTracerRenderer
    {
        #region Private Fields

        // path slots per wave so the wavefront stages can be dispatched in parallel
        private const int WaveSize = 1 << 18;

        private readonly PathTracerSettings _settings;
        private readonly AovSettings _aovSettings;

        private readonly GenerateStage _generateStage;
        private readonly GenerateLightStage _generateLightStage;
        private readonly IntersectStage _intersectStage;
        private readonly ShadeStage _shadeStage;
        private readonly ShadeLightStage _shadeLightStage;
        private readonly LightSumsStage _lightSumsStage;
        private readonly ConnectStage _connectStage;
        private readonly JoinStage _joinStage;
        private readonly ShadowStage _shadowStage;
        private readonly ResolveStage _resolveStage;
        private readonly FoldStage _foldStage;
        private readonly ArgsStage _argsStage;
        private readonly DisplayStage _displayStage;

        private readonly SceneCompiler _sceneCompiler;
        private readonly AccumulationBuffer _accumulation = new AccumulationBuffer();
        private readonly AccumulationBuffer _spectralAccumulation = new AccumulationBuffer(); // the second image in split screen
        private readonly SplatBuffer _splats = new SplatBuffer();
        private readonly SplatBuffer _spectralSplats = new SplatBuffer(); // the spectral image's light in split screen
        private readonly FrameConstantsBuffer _constants = new FrameConstantsBuffer();
        private readonly LivePathStats _liveStats = new LivePathStats();
        private readonly LightPathStats _lightStats = new LightPathStats();
        private readonly DisplayCapture _capture = new DisplayCapture();
        private readonly AccumulationCapture _sumsCapture = new AccumulationCapture();
        private readonly ProbeRecorder _probe = new ProbeRecorder();
        private readonly WaveScheduler _scheduler = new WaveScheduler();

        private RenderParams _params;
        private uint _sampleCount;

        private Camera _camera;
        private Camera _reportedCamera;

        #endregion

        #region Properties

        // check overrides first
        private int TargetSamples => PathTracerOverrides.TargetSamples ?? _settings.TargetSamples;
        private float FrameBudgetMs => PathTracerOverrides.FrameBudgetMs ?? _settings.FrameBudgetMs;
        private float SplitPosition => PathTracerOverrides.SplitPosition ?? _settings.SplitPosition;
        private float LockedWavelength => PathTracerOverrides.LockedWavelength ?? (_settings.LockWavelength ? _settings.LockedWavelength : 0f);

        #endregion

        /**
         * <summary>
         * Creates the renderer and its stages.
         * </summary>
         * <param name="shaders">The compute shaders for each wavefront stage.</param>
         * <param name="settings">The path tracer settings.</param>
         * <param name="aovSettings">Which AOV to show, and how.</param>
         * <param name="spectra">The table that turns RGB colors into spectra.</param>
         */
        public PathTracerRenderer(PathTracerShaders shaders, PathTracerSettings settings, AovSettings aovSettings, SigmoidTable spectra)
        {
            _settings = settings;
            _aovSettings = aovSettings;
            _sceneCompiler = new SceneCompiler(spectra);

            _generateStage = new GenerateStage(shaders.Generate);
            _generateLightStage = new GenerateLightStage(shaders.GenerateLight);
            _intersectStage = new IntersectStage(shaders.Intersect);
            _shadeStage = new ShadeStage(shaders.Shade);
            _shadeLightStage = new ShadeLightStage(shaders.ShadeLight);
            _lightSumsStage = new LightSumsStage(shaders.ShadeLight); // a second kernel in ShadeLight's file
            _connectStage = new ConnectStage(shaders.Connect);
            _joinStage = new JoinStage(shaders.Join);
            _shadowStage = new ShadowStage(shaders.Shadow);
            _resolveStage = new ResolveStage(shaders.Resolve);
            _foldStage = new FoldStage(shaders.Splat);
            _argsStage = new ArgsStage(shaders.Args);
            _displayStage = new DisplayStage(shaders.Display);
        }

        /**
         * <summary>
         * Records this frame's sample, if still accumulating, and the display transform.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="camera">The camera to render from.</param>
         * <param name="display">The displayable image, valid for this frame's render graph.</param>
         * <returns>False if the scene can't be rendered this frame.</returns>
         */
        public bool TryRecord(RenderGraph renderGraph, Camera camera, out TextureHandle display)
        {
            display = TextureHandle.nullHandle;
            if (!TryClaimCamera(camera) || !_sceneCompiler.TryUpdate(_settings.LightShare, out bool sceneChanged))
                return false;

            var pinhole = PinholeCamera.From(camera, _settings.OutputAspectRatio);
            bool spectral = PathTracerOverrides.Spectral ?? _settings.Spectral;
            bool splitScreen = !PathTracerOverrides.Spectral.HasValue && _settings.SplitScreen; // a forced mode is one image
            var renderParams = RenderParams.From(_settings, _aovSettings, pinhole, Application.isPlaying, spectral, splitScreen, LockedWavelength);

            UpdateAccumulation(renderParams, sceneChanged);
            bool accumulating = !_settings.Paused && (TargetSamples == 0 || _sampleCount < TargetSamples);

            BufferHandle constants = _constants.Record(renderGraph, BuildConstants(renderParams));
            var frame = new FrameContext(renderParams, constants, renderParams.Spectral);

            // without split screen the second image is the first buffer again so Display always has two to bind
            BufferHandle accumulation = _accumulation.Import(renderGraph);
            BufferHandle spectralAccumulation = renderParams.SplitScreen ? _spectralAccumulation.Import(renderGraph) : accumulation;
            BufferHandle splats = _splats.Import(renderGraph);
            BufferHandle spectralSplats = renderParams.SplitScreen ? _spectralSplats.Import(renderGraph) : splats;
            if (accumulating)
            {
                BufferHandle livePaths = _liveStats.RecordClear(renderGraph);
                LightStatsBuffers lightStats = renderParams.LightPaths ? _lightStats.RecordClear(renderGraph) : default;
                uint probePixel = PathProbe.PixelIndex(renderParams.RenderSize);
                ProbeBuffers probe = _probe.Import(renderGraph, probePixel);
                var images = new WaveImages(accumulation, spectralAccumulation, splats, spectralSplats);
                RecordWavefront(renderGraph, frame, images, livePaths, lightStats, probe);
                _foldStage.Record(renderGraph, frame, splats, accumulation); // after every wave so the light paths' light joins this frame's sums
                if (renderParams.SplitScreen)
                    _foldStage.Record(renderGraph, frame, spectralSplats, spectralAccumulation);

                _liveStats.RecordReadback(renderGraph, livePaths);
                if (renderParams.LightPaths)
                    _lightStats.RecordReadback(renderGraph, lightStats);

                // the inspector only reads back while it watches a pixel
                if (probePixel != uint.MaxValue)
                    _probe.RecordReadback(renderGraph, probe);
            }
            else
                _scheduler.Idle();

            AccumulationProgress.Report((int)_sampleCount, TargetSamples, accumulating);

            // runs even while paused so exposure works on a frozen image
            display = _displayStage.Record(renderGraph, frame, accumulation, spectralAccumulation, _settings.GamutMapping, _settings.ToneMapping);
            _capture.Record(renderGraph, display, frame.RenderSize);
            _sumsCapture.Record(renderGraph, accumulation, frame.RenderSize);
            return true;
        }

        /**
         * <summary>
         * Releases the persistent accumulation buffer and scene buffers.
         * </summary>
         */
        public void Dispose()
        {
            _accumulation.Dispose();
            _spectralAccumulation.Dispose();
            _splats.Dispose();
            _spectralSplats.Dispose();
            _lightStats.Dispose();
            _constants.Dispose();
            _liveStats.Dispose();
            _probe.Dispose();
            _sceneCompiler.Dispose();
        }

        #region Helpers

        /**
         * <summary>
         * Keeps the renderer on one camera since its sums belong to a single view.
         * </summary>
         * <param name="camera">The camera asking to render.</param>
         * <returns>False if another active camera already owns the renderer.</returns>
         */
        private bool TryClaimCamera(Camera camera)
        {
            if (_camera == null || !_camera.isActiveAndEnabled)
                _camera = camera;

            if (camera == _camera)
                return true;

            if (camera != _reportedCamera)
                Debug.LogWarning($"Path tracer: rendering {_camera.name} only, so {camera.name} is skipped.");

            _reportedCamera = camera;
            return false;
        }

        /**
         * <summary>
         * Restarts the running sums when anything upstream of them changed such as the scene, the camera, the render size
         * or any setting that changes the rendered image. Exposure applies after the average.
         * </summary>
         * <param name="renderParams">This frame's parameters.</param>
         * <param name="sceneChanged">Whether the scene or sky changed this frame.</param>
         */
        private void UpdateAccumulation(in RenderParams renderParams, bool sceneChanged)
        {
            bool resized = _accumulation.Ensure(renderParams.RenderSize);
            _splats.Ensure(renderParams.RenderSize);
            bool requested = PathTracerOverrides.TakeRestart();

            // the second image only exists while split screen is on
            if (renderParams.SplitScreen)
            {
                resized |= _spectralAccumulation.Ensure(renderParams.RenderSize);
                _spectralSplats.Ensure(renderParams.RenderSize);
            }
            else
            {
                _spectralAccumulation.Dispose();
                _spectralSplats.Dispose();
            }

            if (resized || sceneChanged || requested || !renderParams.Equals(_params))
            {
                _sampleCount = 0;
                _scheduler.Restart();
                _params = renderParams;
                LightPathTotals.Reset(_sceneCompiler.LightPower, renderParams.MaxLightVertices, renderParams.Spectral);
            }
        }

        /**
         * <summary>
         * Packs this frame's values into the layout the shaders read.
         * </summary>
         * <param name="renderParams">This frame's parameters.</param>
         * <returns>This frame's constants.</returns>
         */
        private FrameConstants BuildConstants(in RenderParams renderParams)
        {
            return new FrameConstants
            {
                _CameraToWorld = renderParams.Camera.CameraToWorld,
                _TanHalfFov = renderParams.Camera.TanHalfFov,
                _AspectRatio = renderParams.Camera.AspectRatio,
                _OutputScale = renderParams.OutputScale,

                _SkyZenithColor = _sceneCompiler.Sky.Colors.Zenith.linear,
                _SkyHorizonColor = _sceneCompiler.Sky.Colors.Horizon.linear,
                _SkyGroundColor = _sceneCompiler.Sky.Colors.Ground.linear,

                _SkyZenithSpectrum = _sceneCompiler.Sky.ZenithSpectrum,
                _SkyHorizonSpectrum = _sceneCompiler.Sky.HorizonSpectrum,
                _SkyGroundSpectrum = _sceneCompiler.Sky.GroundSpectrum,

                _MaxBounces = (uint)renderParams.MaxBounces,
                _PixelJitter = renderParams.PixelJitter ? 1u : 0u,
                _RussianRoulette = renderParams.RussianRoulette ? 1u : 0u,

                _Aov = (uint)renderParams.Aov,
                _DepthRange = renderParams.DepthRange,
                _NoiseDimension = (uint)renderParams.NoiseDimension,

                _ExposureScale = Mathf.Pow(2f, _settings.Exposure),
                _ApplyExposure = renderParams.Aov == Aov.None ? 1u : 0u, // AOVs are data with fixed encodings so they skip exposure
                _ShowGrayRamp = _settings.ShowGrayRamp ? 1u : 0u,
                _ShowSpectrumStrip = _settings.ShowSpectrumStrip ? 1u : 0u,
                _AccumulatesXyz = renderParams.Spectral && !renderParams.SplitScreen && renderParams.Aov == Aov.None && renderParams.LockedWavelength == 0f ? 1u : 0u, // aovs stay as they are

                _SplitPosition = SplitPosition,
                _SplitScreen = !renderParams.SplitScreen ? 0u : _settings.SplitAxis == SplitAxis.Horizontal ? 2u : 1u,

                // only set while a spectral image is drawn so Display can tell the locked image by it
                _LockedWavelength = renderParams.Spectral || renderParams.SplitScreen ? renderParams.LockedWavelength : 0f,
                _StratifyWavelengths = renderParams.StratifyWavelengths ? 1u : 0u,
                _Upsampling = (uint)renderParams.Upsampling,
                _LightSelection = (uint)renderParams.LightSelection,
                _ProbePixel = PathProbe.PixelIndex(renderParams.RenderSize),
                _MaxLightVertices = (uint)renderParams.MaxLightVertices,
                _Mis = renderParams.Mis ? 1u : 0u,
                _ViewLightVertices = (uint)renderParams.StrategyView.x,
                _ViewCameraVertices = (uint)renderParams.StrategyView.y,
                _ViewWeighted = renderParams.StrategyViewWeighted ? 1u : 0u,
                _Pulse = renderParams.Pulse.On ? 1u : 0u,
                _PulseElapsed = renderParams.Pulse.Elapsed,
                _PulseWindow = renderParams.Pulse.Window,
                _PulseAtCamera = renderParams.Pulse.AtCamera ? 1u : 0u
            };
        }

        /**
         * <summary>
         * Records as many waves as fit in the frame budget, continuing from the scheduler's cursor.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="images">The sums and splats of each image this frame draws.</param>
         * <param name="livePaths">The per-depth live path counts, cleared this frame.</param>
         * <param name="lightStats">The light paths' counts and sums, cleared this frame.</param>
         * <param name="probe">The path inspector's records.</param>
         */
        private void RecordWavefront(RenderGraph renderGraph, in FrameContext frame, in WaveImages images, BufferHandle livePaths, in LightStatsBuffers lightStats, in ProbeBuffers probe)
        {
            SceneBuffers scene = _sceneCompiler.Import(renderGraph);

            int wavesPerSample = (frame.PixelCount + WaveSize - 1) / WaveSize;
            int waves = _scheduler.Plan(FrameBudgetMs, wavesPerSample);
            RenderStats.ReportFrame(_scheduler.MsPerWave * waves, waves);

            for (int i = 0; i < waves; i++)
            {
                // a new sample only starts below the target
                if (_scheduler.Cursor == 0 && TargetSamples != 0 && _sampleCount >= TargetSamples)
                    break;

                int waveStart = _scheduler.Cursor * WaveSize;
                if (frame.Params.SplitScreen)
                {
                    // the same wave twice on the same random numbers so the halves differ only in how color is carried
                    RecordWave(renderGraph, frame.InMode(false), scene, images.Accumulation, images.Splats, livePaths, lightStats, waveStart, probe);
                    RecordWave(renderGraph, frame.InMode(true), scene, images.SpectralAccumulation, images.SpectralSplats, livePaths, lightStats, waveStart, probe);
                }
                else
                    RecordWave(renderGraph, frame, scene, images.Accumulation, images.Splats, livePaths, lightStats, waveStart, probe);

                if (_scheduler.Advance(wavesPerSample))
                    _sampleCount++;
            }
        }

        /**
         * <summary>
         * Records one wave that generates camera rays, intersects and shades once per bounce and then resolves into the sums.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="scene">The scene's buffers, imported this frame.</param>
         * <param name="accumulation">The running sums to add this wave's samples to.</param>
         * <param name="splats">The splat buffer this wave's light paths add to.</param>
         * <param name="livePaths">The per-depth live path counts.</param>
         * <param name="lightStats">The light paths' counts and sums.</param>
         * <param name="waveStart">The first pixel the wave covers.</param>
         * <param name="probe">The path inspector's records.</param>
         */
        private void RecordWave(RenderGraph renderGraph, in FrameContext frame, in SceneBuffers scene, BufferHandle accumulation, BufferHandle splats, BufferHandle livePaths, in LightStatsBuffers lightStats, int waveStart, in ProbeBuffers probe)
        {
            int waveCount = Mathf.Min(WaveSize, frame.PixelCount - waveStart);

            // light paths go first so the wave's camera paths can meet them
            bool lightPhase = frame.Params.LightPaths && scene.LightCount > 0;
            LightVertexBuffers lightVertices = default;
            if (lightPhase)
                lightVertices = RecordLightPhase(renderGraph, frame, scene, splats, lightStats, waveStart, waveCount);

            PathBuffers paths = _generateStage.Record(renderGraph, frame, scene, waveStart, waveCount, _sampleCount, probe);

            // light tracing's camera paths only count the sample
            int cameraDepths = frame.Params.LightTracing ? -1 : frame.MaxBounces;

            // depth 0 is the camera ray's hit so N bounces take N + 1 passes
            for (int depth = 0; depth <= cameraDepths; depth++)
            {
                _intersectStage.Record(renderGraph, frame, paths, scene, depth);

                // before Shade moves the ray and the MIS numbers past this vertex
                if (lightPhase && frame.Params.Mis && depth + 1 < frame.MaxBounces)
                    _joinStage.Record(renderGraph, frame, paths, lightVertices, scene, depth);

                _shadeStage.Record(renderGraph, frame, paths, scene, depth, probe);

                // only the live paths Shade queued get dispatched next so after the last bounce nothing needs to read the queue
                if (depth < frame.MaxBounces)
                {
                    _argsStage.Record(renderGraph, paths, depth, livePaths);
                    _shadowStage.Record(renderGraph, paths, scene, probe); // after Args which sizes its dispatch
                }
            }

            _resolveStage.Record(renderGraph, frame, paths, accumulation, probe);
        }

        /**
         * <summary>
         * Records one wave's light paths from their lamps through every vertex they store.
         * </summary>
         * <param name="renderGraph">The render graph recording this frame.</param>
         * <param name="frame">This frame's context.</param>
         * <param name="scene">The scene's buffers, imported this frame.</param>
         * <param name="splats">The splat buffer the light paths' connections add to.</param>
         * <param name="lightStats">The light paths' counts and sums.</param>
         * <param name="waveStart">The first pixel the wave covers.</param>
         * <param name="count">How many path slots the wave holds.</param>
         * <returns>The wave's light vertices for the camera paths to join.</returns>
         */
        private LightVertexBuffers RecordLightPhase(RenderGraph renderGraph, in FrameContext frame, in SceneBuffers scene, BufferHandle splats, in LightStatsBuffers lightStats, int waveStart, int count)
        {
            PathBuffers lightPaths = _generateLightStage.Record(renderGraph, frame, scene, waveStart, count, _sampleCount, lightStats.Sums, out LightVertexBuffers vertices);
            _connectStage.Record(renderGraph, lightPaths, vertices, scene, splats, _sampleCount, 0); // the lamps seen directly

            // depth counts vertices from the first hit and the queues count bounces from 0
            for (int depth = 1; depth <= frame.Params.MaxLightVertices; depth++)
            {
                _intersectStage.Record(renderGraph, frame, lightPaths, scene, depth - 1);
                _shadeLightStage.Record(renderGraph, frame, lightPaths, vertices, scene, depth);
                _connectStage.Record(renderGraph, lightPaths, vertices, scene, splats, _sampleCount, depth);

                if (depth < frame.Params.MaxLightVertices)
                    _argsStage.Record(renderGraph, lightPaths, depth - 1, lightStats.Counts);
            }

            _lightSumsStage.Record(renderGraph, frame, vertices, lightStats.Sums, waveStart, count, _sampleCount);


            return vertices;
        }

        #endregion
    }
}