namespace Populous.AI.Tactics
{
    /// <summary>A tactic of the library (design catalogue <c>tactics</c>; ids in catalogue order, 0 = none).</summary>
    public enum TacticId : byte
    {
        /// <summary>No tactic.</summary>
        None = 0,
        /// <summary><c>assault</c>.</summary>
        Assault = 1,
        /// <summary><c>combined-assault</c>.</summary>
        CombinedAssault = 2,
        /// <summary><c>rush</c>.</summary>
        Rush = 3,
        /// <summary><c>brave-rush</c>.</summary>
        BraveRush = 4,
        /// <summary><c>siege-magic</c>.</summary>
        SiegeMagic = 5,
        /// <summary><c>firewarrior-siege</c>.</summary>
        FirewarriorSiege = 6,
        /// <summary><c>forward-tower</c>.</summary>
        ForwardTower = 7,
        /// <summary><c>tower-breaker</c>.</summary>
        TowerBreaker = 8,
        /// <summary><c>preacher-infiltration</c>.</summary>
        PreacherInfiltration = 9,
        /// <summary><c>hypno-strike</c>.</summary>
        HypnoStrike = 10,
        /// <summary><c>angel-release</c>.</summary>
        AngelRelease = 11,
        /// <summary><c>amphibious-landing</c>.</summary>
        AmphibiousLanding = 12,
        /// <summary><c>balloon-drop</c>.</summary>
        BalloonDrop = 13,
        /// <summary><c>bridgehead</c>.</summary>
        Bridgehead = 14,
        /// <summary><c>raid</c>.</summary>
        Raid = 15,
        /// <summary><c>wood-starve</c>.</summary>
        WoodStarve = 16,
        /// <summary><c>spy-sabotage</c>.</summary>
        SpySabotage = 17,
        /// <summary><c>feint</c>.</summary>
        Feint = 18,
        /// <summary><c>decoy</c>.</summary>
        Decoy = 19,
        /// <summary><c>terrain-sabotage</c>.</summary>
        TerrainSabotage = 20,
        /// <summary><c>shaman-hunt</c>.</summary>
        ShamanHunt = 21,
        /// <summary><c>turtle</c>.</summary>
        Turtle = 22,
        /// <summary><c>bait-ambush</c>.</summary>
        BaitAmbush = 23,
        /// <summary><c>hut-ambush</c>.</summary>
        HutAmbush = 24,
        /// <summary><c>preacher-wall</c>.</summary>
        PreacherWall = 25,
        /// <summary><c>counter-attack</c>.</summary>
        CounterAttack = 26,
        /// <summary><c>island-cut</c>.</summary>
        IslandCut = 27,
        /// <summary><c>boom</c>.</summary>
        Boom = 28,
        /// <summary><c>convert-race</c>.</summary>
        ConvertRace = 29,
        /// <summary><c>last-stand</c>.</summary>
        LastStand = 30,
    }
}
