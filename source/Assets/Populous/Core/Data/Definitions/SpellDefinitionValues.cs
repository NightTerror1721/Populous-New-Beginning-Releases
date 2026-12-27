using System;
using System.Collections.Generic;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// The fields of a <see cref="SpellDefinition"/> past cost, range, charges and charge time (plan F10.1), filled with an
    /// object initializer. Lists are copied by the definition.
    /// </summary>
    public struct SpellDefinitionValues
    {
        /// <summary>Panel slot (0 first); spells may share a slot (D17).</summary>
        public int Slot;

        /// <summary>True for a spell no tribe may ever cast (the original's Burn).</summary>
        public bool Disabled;

        /// <summary>What the spell is cast at.</summary>
        public SpellTargeting Targeting;

        /// <summary>
        /// The Land bridge's rules: the target's cell must not be open sea (its shore class; a coast cell is fine) and the
        /// shaman must not be in a vehicle; checked at the command and on every turn of her walk.
        /// </summary>
        public bool NeedsLandTarget;

        /// <summary>
        /// Both the target and the caster's end must be in range (Land bridge). The original reads it only in its no-shaman
        /// mode, which is not modelled: kept as data, not read.
        /// </summary>
        public bool BothEndsInRange;

        /// <summary>Projectile the shaman launches (null = the impact happens at once).</summary>
        public string CasterShot;

        /// <summary>Projectile a cast without shaman launches from the sky.</summary>
        public string SkyShot;

        /// <summary>Effects spawned at the impact, in order.</summary>
        public IReadOnlyList<string> ImpactEffects;

        /// <summary>Tags matched by statuses (rebound, immunity): "reboundable"…</summary>
        public IReadOnlyList<string> Tags;

        /// <summary>The other tribes are told of the cast.</summary>
        public bool Announce;

        /// <summary>How long the announcement shows, in turns.</summary>
        public int AnnounceTurns;

        /// <summary>The impact effects follow the targeted entity.</summary>
        public bool FollowTarget;

        /// <summary>No range ring while the spell is chosen.</summary>
        public bool HideRangeRing;

        /// <summary>Icon name of the panel (presentation).</summary>
        public string Icon;

        /// <summary>Cursor name while targeting (presentation).</summary>
        public string Cursor;

        /// <summary>
        /// Where the cast cursor draws its no-sign over the spell icon, pixels right of the pointer (presentation).
        /// </summary>
        public int NoSignX;

        /// <summary>The no-sign's pixels below the icon's top (presentation).</summary>
        public int NoSignY;
    }
}
