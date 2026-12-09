using System.Collections.Generic;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Every traced object enabled in the loaded scenes, added to the registry when enabled and removed when disabled.
     * </summary>
     */
    public static class TracedRegistry
    {
        #region Private Fields

        private static readonly List<Sky> SkyList = new List<Sky>();
        private static readonly List<TracedShape> ShapeList = new List<TracedShape>();
        private static readonly List<BeamEmitter> BeamList = new List<BeamEmitter>();
        private static readonly List<FogVolume> VolumeList = new List<FogVolume>();

        #endregion

        #region Properties

        public static IReadOnlyList<Sky> Skies => SkyList;
        public static IReadOnlyList<TracedShape> Shapes => ShapeList;
        public static IReadOnlyList<BeamEmitter> Beams => BeamList;
        public static IReadOnlyList<FogVolume> Volumes => VolumeList;

        /**
         * <summary>
         * Dirty flag for the scene registry, bumped when a traced object or asset is added, removed or edited. Sky colors and transforms are compared separately.
         * </summary>
         */
        public static int Version { get; private set; }

        #endregion

        public static void Register(Sky sky)
        {
            if (!SkyList.Contains(sky))
                SkyList.Add(sky);
        }

        public static void Unregister(Sky sky)
        {
            SkyList.Remove(sky);
        }

        public static void Register(TracedShape shape)
        {
            if (!ShapeList.Contains(shape))
                ShapeList.Add(shape);

            MarkChanged();
        }

        public static void Unregister(TracedShape shape)
        {
            ShapeList.Remove(shape);
            MarkChanged();
        }

        public static void Register(BeamEmitter beam)
        {
            if (!BeamList.Contains(beam))
                BeamList.Add(beam);

            MarkChanged();
        }

        public static void Unregister(BeamEmitter beam)
        {
            BeamList.Remove(beam);
            MarkChanged();
        }

        public static void Register(FogVolume volume)
        {
            if (!VolumeList.Contains(volume))
                VolumeList.Add(volume);

            MarkChanged();
        }

        public static void Unregister(FogVolume volume)
        {
            VolumeList.Remove(volume);
            MarkChanged();
        }

        public static void MarkChanged()
        {
            Version++;
        }
    }
}