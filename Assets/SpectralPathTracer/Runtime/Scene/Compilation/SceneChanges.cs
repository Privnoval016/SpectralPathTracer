using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpectralPathTracer
{
    /**
     * <summary>
     * Stores what the last scene build saw so the compiler rebuilds only when something changed.
     * </summary>
     */
    public class SceneChanges
    {
        #region Private Fields

        private readonly List<Matrix4x4> _transforms = new List<Matrix4x4>();
        private readonly List<EmitterState?> _emitters = new List<EmitterState?>();
        private readonly List<Matrix4x4> _beamTransforms = new List<Matrix4x4>();
        private readonly List<EmitterState> _beamEmitters = new List<EmitterState>();
        private readonly List<Matrix4x4> _volumeTransforms = new List<Matrix4x4>();

        private int _builtVersion = -1;

        #endregion

        /**
         * <summary>
         * Compares the registered shapes against the last build.
         * </summary>
         * <returns>True if a shape, beam or fog volume was added, removed, edited or moved, or an emitter changed.</returns>
         */
        public bool HasChanged()
        {
            if (_builtVersion != TracedRegistry.Version)
                return true;

            // moving an object doesn't bump a version so compare every transform to the last build
            IReadOnlyList<TracedShape> shapes = TracedRegistry.Shapes;
            if (shapes.Count != _transforms.Count)
                return true;

            for (int i = 0; i < shapes.Count; i++)
            {
                if (!shapes[i].transform.localToWorldMatrix.Equals(_transforms[i])) // equals
                    return true;

                if (!Nullable.Equals(StateOf(shapes[i]), _emitters[i]))
                    return true;
            }


            return BeamsChanged() || VolumesChanged();
        }

        /**
         * <summary>
         * Records the registered shapes as the last build.
         * </summary>
         */
        public void Remember()
        {
            _transforms.Clear();
            _emitters.Clear();

            IReadOnlyList<TracedShape> shapes = TracedRegistry.Shapes;
            for (int i = 0; i < shapes.Count; i++)
            {
                _transforms.Add(shapes[i].transform.localToWorldMatrix);
                _emitters.Add(StateOf(shapes[i]));
            }

            _beamTransforms.Clear();
            _beamEmitters.Clear();

            IReadOnlyList<BeamEmitter> beams = TracedRegistry.Beams;
            for (int i = 0; i < beams.Count; i++)
            {
                _beamTransforms.Add(beams[i].transform.localToWorldMatrix);
                _beamEmitters.Add(beams[i].Emitter.State);
            }

            // a volume's settings bump the version so only its transform needs remembering
            _volumeTransforms.Clear();
            IReadOnlyList<FogVolume> volumes = TracedRegistry.Volumes;
            for (int i = 0; i < volumes.Count; i++)
                _volumeTransforms.Add(volumes[i].transform.localToWorldMatrix);

            _builtVersion = TracedRegistry.Version;
        }

        #region Helpers

        /**
         * <summary>
         * Compares the registered beams against the last build, the same way as shapes.
         * </summary>
         * <returns>True if a beam was added, removed, moved or had its emitter changed.</returns>
         */
        private bool BeamsChanged()
        {
            IReadOnlyList<BeamEmitter> beams = TracedRegistry.Beams;
            if (beams.Count != _beamTransforms.Count)
                return true;

            for (int i = 0; i < beams.Count; i++)
            {
                if (!beams[i].transform.localToWorldMatrix.Equals(_beamTransforms[i]) || !beams[i].Emitter.State.Equals(_beamEmitters[i]))
                    return true;
            }


            return false;
        }

        /**
         * <summary>
         * Compares the registered fog volumes' transforms against the last build.
         * </summary>
         * <returns>True if a volume was added, removed or moved.</returns>
         */
        private bool VolumesChanged()
        {
            IReadOnlyList<FogVolume> volumes = TracedRegistry.Volumes;
            if (volumes.Count != _volumeTransforms.Count)
                return true;

            for (int i = 0; i < volumes.Count; i++)
            {
                if (!volumes[i].transform.localToWorldMatrix.Equals(_volumeTransforms[i]))
                    return true;
            }


            return false;
        }

        /**
         * <summary>
         * Returns the state of a shape's emitter, if any, and only if it is enabled.
         * </summary>
         * <param name="shape">The shape.</param>
         * <returns>The emitter's state, or null.</returns>
         */
        private static EmitterState? StateOf(TracedShape shape)
        {
            return Emitter.On(shape)?.State;
        }

        #endregion
    }
}
