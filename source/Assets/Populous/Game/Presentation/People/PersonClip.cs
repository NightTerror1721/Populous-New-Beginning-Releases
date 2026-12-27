using System;
using UnityEngine;

namespace Populous.Presentation.People
{
    /// <summary>One clip of a look for one tribe, ready to draw: 8 directions × frames of sprites, and its pace in ticks.</summary>
    public sealed class PersonClip
    {
        /// <summary>Directions of every clip.</summary>
        public const int Directions = 8;

        private readonly Sprite[] _cells;

        /// <summary>A clip; <paramref name="cells"/> is row-major, direction × frames + frame.</summary>
        public PersonClip(string name, int framesPerDirection, int ticksPerFrame, bool loops, Sprite[] cells, bool isPlaceholder)
        {
            if (framesPerDirection < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(framesPerDirection));
            }

            if (cells == null || cells.Length < Directions * framesPerDirection)
            {
                throw new ArgumentException(name + ": needs " + (Directions * framesPerDirection) + " cells", nameof(cells));
            }

            Name = name;
            FramesPerDirection = framesPerDirection;
            TicksPerFrame = Math.Max(1, ticksPerFrame);
            Loops = loops;
            IsPlaceholder = isPlaceholder;
            _cells = cells;
        }

        /// <summary>"stand", "walk"…</summary>
        public string Name { get; }

        /// <summary>Frames of each direction.</summary>
        public int FramesPerDirection { get; }

        /// <summary>Simulation ticks each frame is shown.</summary>
        public int TicksPerFrame { get; }

        /// <summary>False for clips played once.</summary>
        public bool Loops { get; }

        /// <summary>True when the art was missing and the clip shows the placeholder.</summary>
        public bool IsPlaceholder { get; }

        /// <summary>Ticks of one pass of the clip.</summary>
        public int TicksPerLoop => FramesPerDirection * TicksPerFrame;

        /// <summary>The sprite of a direction (0-7) and frame.</summary>
        public Sprite Get(int direction, int frame) => _cells[(direction * FramesPerDirection) + frame];

        /// <summary>The frame shown <paramref name="ticks"/> after the clip started (wraps when it loops, else holds the last).</summary>
        public int FrameAt(long ticks)
        {
            if (ticks <= 0)
            {
                return 0;
            }

            long frame = ticks / TicksPerFrame;
            return Loops ? (int)(frame % FramesPerDirection) : (int)Math.Min(frame, FramesPerDirection - 1);
        }

        /// <summary>A one-frame clip showing <paramref name="sprite"/> in every direction.</summary>
        public static PersonClip Single(string name, Sprite sprite, bool isPlaceholder)
        {
            var cells = new Sprite[Directions];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = sprite;
            }

            return new PersonClip(name, 1, 1, true, cells, isPlaceholder);
        }
    }
}
