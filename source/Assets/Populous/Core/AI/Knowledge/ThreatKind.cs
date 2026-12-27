namespace Populous.AI.Knowledge
{
    /// <summary>What kind of danger a threat is (plan F15.3, design module <c>threats</c>).</summary>
    public enum ThreatKind : byte
    {
        /// <summary>An enemy group at the base.</summary>
        BaseAttack = 0,
        /// <summary>An enemy group on people or lone buildings away from the base.</summary>
        Raid = 1,
        /// <summary>Own buildings being hit.</summary>
        Siege = 2,
        /// <summary>An enemy spy unmasked near the base.</summary>
        SpyInBase = 3,
        /// <summary>Enemy preachers converting own people.</summary>
        PreacherConverting = 4,
        /// <summary>An enemy group within reach of the own shaman.</summary>
        ShamanInDanger = 5,
        /// <summary>An enemy shaman near own assets.</summary>
        EnemyShamanNear = 6,
        /// <summary>An enemy land bridge cast near own land.</summary>
        BridgeLanding = 7,
        /// <summary>Enemy terrain spells (erosion, earthquake, swamp…) on own land.</summary>
        TerrainAttack = 8,
        /// <summary>Damage with no seen attacker (invisible people, spells).</summary>
        SpellHazard = 9,

        /// <summary>Enemy buildings (plans included) on own territory with no enemy people there (the original: an intruder
        /// too).</summary>
        Intrusion = 10,
    }
}
