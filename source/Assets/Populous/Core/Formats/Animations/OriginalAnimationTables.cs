using System;

namespace Populous.Formats.Animations
{
    /// <summary>
    /// The three animation tables of people (<c>VSTART-0.ANI</c>, <c>VFRA-0.ANI</c>, <c>VELE-0.ANI</c>). An animation has 8
    /// directions; each direction starts at a frame and the frames form a loop through <see cref="NextFrame"/>; each frame is a
    /// list of elements. A direction may reuse the frames of another one flipped (<see cref="IsMirrored"/>).
    /// </summary>
    public sealed class OriginalAnimationTables
    {
        /// <summary>Directions of every animation.</summary>
        public const int Directions = 8;

        /// <summary>Longest frame loop accepted; longer loops are a broken table.</summary>
        public const int MaxFramesPerDirection = 64;

        private readonly ushort[] _startFrame;
        private readonly bool[] _startMirrored;
        private readonly ushort[] _frameFirstElement;
        private readonly ushort[] _frameNext;
        private readonly OriginalFrameElement[] _elements;

        internal OriginalAnimationTables(ushort[] startFrame, bool[] startMirrored, ushort[] frameFirstElement,
            ushort[] frameNext, OriginalFrameElement[] elements)
        {
            _startFrame = startFrame;
            _startMirrored = startMirrored;
            _frameFirstElement = frameFirstElement;
            _frameNext = frameNext;
            _elements = elements;
        }

        /// <summary>Animations (start records / 8).</summary>
        public int AnimationCount => _startFrame.Length / Directions;

        /// <summary>Start records (animations × 8).</summary>
        public int StartCount => _startFrame.Length;

        /// <summary>Frame records, the dummy record 0 included.</summary>
        public int FrameCount => _frameNext.Length;

        /// <summary>Element records, the dummy record 0 included.</summary>
        public int ElementCount => _elements.Length;

        /// <summary>The first frame of one direction of an animation.</summary>
        public int FirstFrame(int animation, int direction) => _startFrame[StartIndex(animation, direction)];

        /// <summary>True when the direction draws another direction's frames flipped.</summary>
        public bool IsMirrored(int animation, int direction) => _startMirrored[StartIndex(animation, direction)];

        /// <summary>The frame after this one (the loop comes back to the first).</summary>
        public int NextFrame(int frame) => _frameNext[frame];

        /// <summary>The first element of a frame; 0 when it has none.</summary>
        public int FirstElement(int frame) => _frameFirstElement[frame];

        /// <summary>An element record.</summary>
        public OriginalFrameElement Element(int index) => _elements[index];

        /// <summary>Frames in the loop of one direction.</summary>
        public int FramesPerDirection(int animation, int direction)
        {
            int first = FirstFrame(animation, direction);
            int count = 1;
            for (int frame = NextFrame(first); frame != first; frame = NextFrame(frame))
            {
                if (++count > MaxFramesPerDirection || (uint)frame >= (uint)_frameNext.Length)
                {
                    throw new InvalidOperationException("animation " + animation + " direction " + direction
                        + " has no closed frame loop");
                }
            }

            return count;
        }

        /// <summary>The frame at a step of the loop of one direction (step 0 = the first frame).</summary>
        public int FrameAt(int animation, int direction, int step)
        {
            int frame = FirstFrame(animation, direction);
            for (int i = 0; i < step; i++)
            {
                frame = NextFrame(frame);
            }

            return frame;
        }

        private int StartIndex(int animation, int direction)
        {
            if ((uint)direction >= Directions)
            {
                throw new ArgumentOutOfRangeException(nameof(direction), direction, "0 … 7");
            }

            int index = (animation * Directions) + direction;
            if ((uint)animation >= (uint)AnimationCount)
            {
                throw new ArgumentOutOfRangeException(nameof(animation), animation, "0 … " + (AnimationCount - 1));
            }

            return index;
        }
    }
}
