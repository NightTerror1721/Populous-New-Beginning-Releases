using UnityEngine;

namespace Populous.UI.Hud.Announcements
{
    /// <summary>One sparkle: position, motion, sprite and colour.</summary>
    public struct Sparkle
    {
        /// <summary>Position after the last step (virtual px).</summary>
        public Vector2Int Position;

        /// <summary>Position before the last step (drawn between the two).</summary>
        public Vector2Int Previous;

        /// <summary>Speed, px a step.</summary>
        public int Speed;

        /// <summary>Heading, 0 … 2,047.</summary>
        public int Heading;

        /// <summary>Turn rate a step.</summary>
        public int Turn;

        /// <summary>Slow-down factor, /64.</summary>
        public int Decel;

        /// <summary>0 = none, else the sprite kind (<see cref="SparkleSprite"/>).</summary>
        public SparkleSprite Sprite;

        /// <summary>Frame of the 6-frame loop.</summary>
        public byte Frame;

        /// <summary>Tint: 0 untinted, 1 … 8 a tribe's.</summary>
        public byte Colour;

        /// <summary>Alive.</summary>
        public bool Alive => Sprite != SparkleSprite.None;
    }
}
