using System;
using Populous.Core.Spatial;

namespace Populous.Data.Levels
{
    /// <summary>
    /// A guard or patrol the level gives a computer tribe (posts plan D4): the tribe's AI staffs it like its own posts. Units
    /// are warriors and firewarriors (1-16 in all).
    /// </summary>
    public sealed class LevelPost
    {
        /// <summary>Most units of one post.</summary>
        public const int MaxUnits = 16;

        /// <summary>A post. <paramref name="relevance"/> -1 = the AI's default for the kind.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Units outside 1-16 in all, a negative count or relevance outside -1-100.</exception>
        public LevelPost(LevelPostKind kind, CellCoord cell, CellCoord to, int warriors, int firewarriors, LevelPostMode mode, int relevance, bool locked)
        {
            if (warriors < 0 || firewarriors < 0 || warriors + firewarriors < 1 || warriors + firewarriors > MaxUnits)
            {
                throw new ArgumentOutOfRangeException(nameof(warriors), warriors + firewarriors, "a post has 1-16 units");
            }

            if (relevance < -1 || relevance > 100)
            {
                throw new ArgumentOutOfRangeException(nameof(relevance), relevance, "relevance is -1 (default) or 0-100");
            }

            Kind = kind;
            Cell = cell;
            To = kind == LevelPostKind.Patrol ? to : cell;
            Warriors = warriors;
            Firewarriors = firewarriors;
            Mode = mode;
            Relevance = relevance;
            Locked = locked;
        }

        /// <summary>Guard or patrol.</summary>
        public LevelPostKind Kind { get; }

        /// <summary>The guarded cell, a patrol's first end.</summary>
        public CellCoord Cell { get; }

        /// <summary>A patrol's second end (a guard's own cell).</summary>
        public CellCoord To { get; }

        /// <summary>Warriors wanted.</summary>
        public int Warriors { get; }

        /// <summary>Firewarriors wanted.</summary>
        public int Firewarriors { get; }

        /// <summary>How it is kept.</summary>
        public LevelPostMode Mode { get; }

        /// <summary>0-100, or -1 for the AI's default.</summary>
        public int Relevance { get; }

        /// <summary>The AI may not move, change or remove it.</summary>
        public bool Locked { get; }
    }
}
