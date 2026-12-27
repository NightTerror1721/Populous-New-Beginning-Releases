using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Pieces;
using Populous.Data.Scripts;

namespace Populous.Data.Levels
{
    /// <summary>
    /// The gates of a trigger (plan F10.6, D22): how many times it fires (0 = unlimited), a one-in-n chance, the turns it rests
    /// after firing, worship added to the need after the first fire (the original's growth), a delay between being met and
    /// firing, and whether it starts active.
    /// </summary>
    public readonly struct TriggerGates : IEquatable<TriggerGates>
    {
        /// <summary>Gates.</summary>
        /// <exception cref="ArgumentException">A negative value.</exception>
        public TriggerGates(int uses, int chanceOneIn = 0, int cooldownTurns = 1, int growth = 0, int delayTurns = 0, bool startActive = true,
            bool dormantAfterFire = false)
        {
            if (uses < 0 || chanceOneIn < 0 || cooldownTurns < 0 || growth < 0 || delayTurns < 0)
            {
                throw new ArgumentException("trigger gates cannot be negative");
            }

            Uses = uses;
            ChanceOneIn = chanceOneIn;
            CooldownTurns = cooldownTurns;
            Growth = growth;
            DelayTurns = delayTurns;
            StartActive = startActive;
            DormantAfterFire = dormantAfterFire;
        }

        /// <summary>Fires before it is spent (0 = unlimited).</summary>
        public int Uses { get; }

        /// <summary>When above 1, a met trigger fires only one time in this many checks.</summary>
        public int ChanceOneIn { get; }

        /// <summary>Turns it rests after firing.</summary>
        public int CooldownTurns { get; }

        /// <summary>Added to the worship needed after the first fire.</summary>
        public int Growth { get; }

        /// <summary>Turns between being met and firing (the obelisk's 51).</summary>
        public int DelayTurns { get; }

        /// <summary>Active from the level start (else a link or script activates it).</summary>
        public bool StartActive { get; }

        /// <summary>
        /// After firing it goes inactive until a link or script activates it again; its site stays.
        /// </summary>
        public bool DormantAfterFire { get; }

        /// <inheritdoc />
        public bool Equals(TriggerGates other) =>
            Uses == other.Uses && ChanceOneIn == other.ChanceOneIn && CooldownTurns == other.CooldownTurns && Growth == other.Growth
            && DelayTurns == other.DelayTurns && StartActive == other.StartActive && DormantAfterFire == other.DormantAfterFire;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is TriggerGates other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Uses ^ (CooldownTurns << 8) ^ (Growth << 16);
    }
}
