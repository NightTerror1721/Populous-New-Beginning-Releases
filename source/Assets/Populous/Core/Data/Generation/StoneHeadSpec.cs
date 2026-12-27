using System;
using System.Collections.Generic;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The stone heads of a generated map (plan F19.6 F19.6.4, §9.2): how many, where, and what they give. Each head is a
    /// worship site with a level trigger built only from existing pieces (worship → give-rewards spell-charges). Auto: the
    /// spell is drawn by seed and the rest follows its power (<see cref="HeadAuto"/>); Custom: <see cref="Custom"/> per head
    /// index (unset heads = Auto). The rewards never move a head: the heads stage draws the same numbers in both modes.
    /// </summary>
    public sealed class StoneHeadSpec
    {
        /// <summary>Most heads on a map.</summary>
        public const int MaxCount = 16;

        private readonly SpellTier[] _tiers;
        private readonly string[] _specials;
        private readonly HeadReward[] _custom;

        /// <summary>A spec of <paramref name="count"/> heads.</summary>
        /// <param name="count">0-16, total on the map.</param>
        /// <param name="tiers">Spell tiers a head may give (at least one when count &gt; 0).</param>
        /// <param name="specials">Special spells a head may give (bloodlust, teleport, armageddon); empty = never.</param>
        /// <param name="uses">Times a head can be worshipped (1-8; Auto heads).</param>
        /// <param name="placement">Where the heads go (a type may force Centre).</param>
        /// <param name="mode">Auto or Custom rewards.</param>
        /// <param name="custom">Custom rewards by head index (kept in Auto too, so a mode switch loses nothing); at most 16.</param>
        public StoneHeadSpec(int count, IReadOnlyList<SpellTier> tiers, IReadOnlyList<string> specials, int uses,
            HeadPlacement placement, HeadMode mode = HeadMode.Auto, IReadOnlyList<HeadReward> custom = null)
        {
            if (count < 0 || count > MaxCount)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            if (mode != HeadMode.Auto && mode != HeadMode.Custom)
            {
                throw new ArgumentOutOfRangeException(nameof(mode));
            }

            if (custom != null && custom.Count > MaxCount)
            {
                throw new ArgumentOutOfRangeException(nameof(custom));
            }

            if (uses < 1 || uses > 8)
            {
                throw new ArgumentOutOfRangeException(nameof(uses));
            }

            _tiers = tiers == null ? Array.Empty<SpellTier>() : Copy(tiers);
            _specials = specials == null ? Array.Empty<string>() : Copy(specials);
            if (count > 0 && _tiers.Length == 0 && _specials.Length == 0)
            {
                throw new ArgumentException("heads need a spell tier or a special", nameof(tiers));
            }

            _custom = custom == null ? Array.Empty<HeadReward>() : Trimmed(custom);
            Count = count;
            Mode = mode;
            Uses = uses;
            Placement = placement;
        }

        /// <summary>4 heads, low and mid spells, no specials, 2 uses, contested places, Auto rewards.</summary>
        public static StoneHeadSpec Default { get; } =
            new StoneHeadSpec(4, new[] { SpellTier.Low, SpellTier.Mid }, null, 2, HeadPlacement.Contested);

        /// <summary>Heads on the map.</summary>
        public int Count { get; }

        /// <summary>Spell tiers a head may give.</summary>
        public IReadOnlyList<SpellTier> Tiers => _tiers;

        /// <summary>Special spells a head may give.</summary>
        public IReadOnlyList<string> Specials => _specials;

        /// <summary>Auto or Custom rewards.</summary>
        public HeadMode Mode { get; }

        /// <summary>Custom rewards by head index, trailing unset ones dropped (an index past the end = unset).</summary>
        public IReadOnlyList<HeadReward> Custom => _custom;

        /// <summary>The custom reward of head <paramref name="index"/> in Custom mode; unset (default) otherwise.</summary>
        public HeadReward CustomOf(int index) =>
            Mode == HeadMode.Custom && index >= 0 && index < _custom.Length ? _custom[index] : default;

        /// <summary>A copy with another count; custom values of heads 1…min(old, new) are kept (the rest too, unused).</summary>
        public StoneHeadSpec WithCount(int count) => new StoneHeadSpec(count, _tiers, _specials, Uses, Placement, Mode, _custom);

        /// <summary>A copy in <paramref name="mode"/>.</summary>
        public StoneHeadSpec WithMode(HeadMode mode) => new StoneHeadSpec(Count, _tiers, _specials, Uses, Placement, mode, _custom);

        /// <summary>A copy with head <paramref name="index"/> set to <paramref name="reward"/> (default = back to Auto).</summary>
        public StoneHeadSpec WithCustom(int index, HeadReward reward)
        {
            if (index < 0 || index >= MaxCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            var custom = new HeadReward[Math.Max(_custom.Length, index + 1)];
            Array.Copy(_custom, custom, _custom.Length);
            custom[index] = reward;
            return new StoneHeadSpec(Count, _tiers, _specials, Uses, Placement, Mode, custom);
        }

        /// <summary>A copy with every head back to Auto.</summary>
        public StoneHeadSpec WithoutCustom() => new StoneHeadSpec(Count, _tiers, _specials, Uses, Placement, Mode, null);

        /// <summary>A copy with other tiers, specials, uses or placement (null = kept); mode and custom values kept.</summary>
        public StoneHeadSpec With(IReadOnlyList<SpellTier> tiers = null, IReadOnlyList<string> specials = null, int? uses = null,
            HeadPlacement? placement = null) =>
            new StoneHeadSpec(Count, tiers ?? _tiers, specials ?? _specials, uses ?? Uses, placement ?? Placement, Mode, _custom);

        /// <summary>Times each head can be worshipped.</summary>
        public int Uses { get; }

        /// <summary>Where the heads go.</summary>
        public HeadPlacement Placement { get; }

        private static HeadReward[] Trimmed(IReadOnlyList<HeadReward> list)
        {
            int n = list.Count;
            while (n > 0 && !list[n - 1].IsSet)
            {
                n--;
            }

            var copy = new HeadReward[n];
            for (int i = 0; i < n; i++)
            {
                copy[i] = list[i];
            }

            return copy;
        }

        private static T[] Copy<T>(IReadOnlyList<T> list)
        {
            var copy = new T[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                copy[i] = list[i];
            }

            return copy;
        }
    }
}
