using System;
using System.Collections.Generic;
using UnityEngine;

namespace Populous.Presentation.Effects
{
    /// <summary>One imported effect strip: its frames (one per game turn), blend and loop.</summary>
    public sealed class EffectStrip
    {
        /// <summary>A strip.</summary>
        public EffectStrip(string id, Texture2D[] frames, EffectBlend blend, bool loops, int anchor = 32)
        {
            Id = id;
            Frames = frames ?? Array.Empty<Texture2D>();
            Blend = blend;
            Loops = loops;
            Anchor = anchor < 0 ? 32 : anchor;
        }

        /// <summary>Name.</summary>
        public string Id { get; }

        /// <summary>Frames.</summary>
        public Texture2D[] Frames { get; }

        /// <summary>Blend.</summary>
        public EffectBlend Blend { get; }

        /// <summary>True when it loops.</summary>
        public bool Loops { get; }

        /// <summary>How much of a frame's height stands above its point, in 32ths (the 1.5 draws at y − h; splash y − h · 20/32).</summary>
        public int Anchor { get; }

        /// <summary>The frame shown <paramref name="turns"/> animation steps (frames of the animation clock) after it started.</summary>
        public Texture2D FrameAt(long turns)
        {
            if (Frames.Length == 0)
            {
                return null;
            }

            long index = Loops ? turns % Frames.Length : Math.Min(turns, Frames.Length - 1);
            return Frames[Math.Max(0, (int)index)];
        }
    }
}
