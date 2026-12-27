using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// A spell (plan F10.1, D17): its economy (cost, range, charges, the original's optimal charge time), its panel slot, how it
    /// targets, what it launches and which effects it spawns at the impact. Effects and projectiles are referred to by id and
    /// checked when the match compiles its content.
    /// </summary>
    public sealed class SpellDefinition : IEquatable<SpellDefinition>
    {
        private static readonly string[] None = Array.Empty<string>();

        private readonly string[] _impact;
        private readonly string[] _tags;

        /// <summary>A spell definition.</summary>
        /// <exception cref="ArgumentException">Invalid id, a negative value or an invalid id in a list.</exception>
        public SpellDefinition(string id, int manaCost, int range, int maxCharges, int optimalChargeSeconds, in SpellDefinitionValues values = default)
        {
            Id = DefinitionId.Require(id, "spell");
            ManaCost = DefinitionId.NotNegative(manaCost, id, "manaCost");
            Range = DefinitionId.NotNegative(range, id, "range");
            MaxCharges = DefinitionId.NotNegative(maxCharges, id, "maxCharges");
            OptimalChargeSeconds = DefinitionId.NotNegative(optimalChargeSeconds, id, "optimalChargeSeconds");
            Slot = DefinitionId.NotNegative(values.Slot, id, "slot");
            Enabled = !values.Disabled;
            Targeting = values.Targeting;
            NeedsLandTarget = values.NeedsLandTarget;
            BothEndsInRange = values.BothEndsInRange;
            CasterShot = OptionalId(values.CasterShot, id, "casterShot");
            SkyShot = OptionalId(values.SkyShot, id, "skyShot");
            _impact = Ids(values.ImpactEffects, id, "impact");
            _tags = Ids(values.Tags, id, "tags");
            Announce = values.Announce;
            AnnounceTurns = DefinitionId.NotNegative(values.AnnounceTurns, id, "announceTurns");
            FollowTarget = values.FollowTarget;
            ShowRangeRing = !values.HideRangeRing;
            Icon = values.Icon;
            Cursor = values.Cursor;
            NoSignX = DefinitionId.NotNegative(values.NoSignX, id, "noSignX");
            NoSignY = DefinitionId.NotNegative(values.NoSignY, id, "noSignY");
        }

        /// <summary>Stable id ("blast", "convert"…).</summary>
        public string Id { get; }

        /// <summary>Mana for one charge.</summary>
        public int ManaCost { get; }

        /// <summary>Casting range in world units (512 per cell), before the altitude band and building bonus.</summary>
        public int Range { get; }

        /// <summary>Charges a tribe can hold.</summary>
        public int MaxCharges { get; }

        /// <summary>The original's optimal charge time in seconds (<c>*_OPT_S</c>): the income hint, not a cooldown.</summary>
        public int OptimalChargeSeconds { get; }

        /// <summary>Panel slot (0 first).</summary>
        public int Slot { get; }

        /// <summary>False for a spell nobody can cast.</summary>
        public bool Enabled { get; }

        /// <summary>What the spell is cast at.</summary>
        public SpellTargeting Targeting { get; }

        /// <summary>The target must be land.</summary>
        public bool NeedsLandTarget { get; }

        /// <summary>Both ends of the spell must be in range.</summary>
        public bool BothEndsInRange { get; }

        /// <summary>Projectile launched by the shaman, or null.</summary>
        public string CasterShot { get; }

        /// <summary>Projectile launched from the sky without a shaman, or null.</summary>
        public string SkyShot { get; }

        /// <summary>Effects spawned at the impact, in order.</summary>
        public IReadOnlyList<string> ImpactEffects => _impact;

        /// <summary>Tags (rebound, immunity).</summary>
        public IReadOnlyList<string> Tags => _tags;

        /// <summary>The other tribes are told of the cast.</summary>
        public bool Announce { get; }

        /// <summary>How long the announcement shows, in turns.</summary>
        public int AnnounceTurns { get; }

        /// <summary>The impact effects follow the targeted entity.</summary>
        public bool FollowTarget { get; }

        /// <summary>The range ring shows while targeting.</summary>
        public bool ShowRangeRing { get; }

        /// <summary>Icon name (presentation), or null.</summary>
        public string Icon { get; }

        /// <summary>Cursor name (presentation), or null.</summary>
        public string Cursor { get; }

        /// <summary>The cast cursor's no-sign offset right of the pointer, pixels (presentation).</summary>
        public int NoSignX { get; }

        /// <summary>The cast cursor's no-sign offset below the icon's top, pixels (presentation).</summary>
        public int NoSignY { get; }

        /// <inheritdoc />
        public bool Equals(SpellDefinition other) =>
            other != null && Id == other.Id && ManaCost == other.ManaCost && Range == other.Range && MaxCharges == other.MaxCharges
            && OptimalChargeSeconds == other.OptimalChargeSeconds && Slot == other.Slot && Enabled == other.Enabled && Targeting == other.Targeting
            && NeedsLandTarget == other.NeedsLandTarget && BothEndsInRange == other.BothEndsInRange && CasterShot == other.CasterShot
            && SkyShot == other.SkyShot && Same(_impact, other._impact) && Same(_tags, other._tags) && Announce == other.Announce
            && AnnounceTurns == other.AnnounceTurns && FollowTarget == other.FollowTarget && ShowRangeRing == other.ShowRangeRing
            && Icon == other.Icon && Cursor == other.Cursor && NoSignX == other.NoSignX && NoSignY == other.NoSignY;

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as SpellDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Id);

        /// <inheritdoc />
        public override string ToString() => "spell " + Id;

        /// <summary>True when both lists hold the same texts in the same order.</summary>
        internal static bool Same(IReadOnlyList<string> a, IReadOnlyList<string> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>A checked copy of a list of ids (empty for null).</summary>
        internal static string[] Ids(IReadOnlyList<string> values, string owner, string field)
        {
            if (values == null || values.Count == 0)
            {
                return None;
            }

            var copy = new string[values.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = DefinitionId.Require(values[i], owner + " " + field);
            }

            return copy;
        }

        private static string OptionalId(string value, string id, string field) =>
            value == null ? null : DefinitionId.Require(value, "spell \"" + id + "\" " + field);
    }
}
