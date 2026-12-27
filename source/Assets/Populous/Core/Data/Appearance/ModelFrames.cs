using System;
using System.Collections.Generic;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// The keyframes of an animated model (the original morph slots): one mesh per keyframe with the model's own faces at that
    /// keyframe's points, and how many frames each keyframe spans (the slot's steps + 1); frame f of a keyframe is drawn f /
    /// steps of the way to the next keyframe, the last keyframe going back to the first. The frame counter is the thing's.
    /// </summary>
    public sealed class ModelFrames
    {
        private readonly string[] _meshes;
        private readonly int[] _steps;

        /// <summary>Keyframes: <paramref name="meshes"/> (asset path#name) and frames per keyframe (at least 1 each).</summary>
        /// <exception cref="ArgumentException">No keyframe, counts that differ, an empty mesh or a step below 1.</exception>
        public ModelFrames(IReadOnlyList<string> meshes, IReadOnlyList<int> steps)
        {
            if (meshes == null || steps == null || meshes.Count == 0 || meshes.Count != steps.Count)
            {
                throw new ArgumentException("keyframes need one mesh and one step count each");
            }

            _meshes = new string[meshes.Count];
            _steps = new int[steps.Count];
            for (int i = 0; i < _meshes.Length; i++)
            {
                if (string.IsNullOrEmpty(meshes[i]) || steps[i] < 1)
                {
                    throw new ArgumentException("keyframe " + i + " has no mesh or fewer than 1 frame");
                }

                _meshes[i] = meshes[i];
                _steps[i] = steps[i];
                TotalFrames += steps[i];
            }
        }

        /// <summary>Keyframes.</summary>
        public int Count => _meshes.Length;

        /// <summary>Frames of the whole cycle.</summary>
        public int TotalFrames { get; }

        /// <summary>Mesh of keyframe <paramref name="index"/>.</summary>
        public string Mesh(int index) => _meshes[index];

        /// <summary>Frames keyframe <paramref name="index"/> spans.</summary>
        public int Steps(int index) => _steps[index];

        /// <summary>
        /// Where frame <paramref name="frame"/> of the cycle falls: its keyframe, and the part of the way to the next one in
        /// <paramref name="part"/> of <paramref name="of"/>.
        /// </summary>
        public int KeyframeOf(int frame, out int part, out int of)
        {
            int f = TotalFrames > 0 ? ((frame % TotalFrames) + TotalFrames) % TotalFrames : 0;
            for (int k = 0; k < _steps.Length; k++)
            {
                if (f < _steps[k])
                {
                    part = f;
                    of = _steps[k];
                    return k;
                }

                f -= _steps[k];
            }

            part = 0;
            of = 1;
            return 0;
        }
    }
}
