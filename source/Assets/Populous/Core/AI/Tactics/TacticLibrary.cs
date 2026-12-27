using Populous.Data.AI;

namespace Populous.AI.Tactics
{
    /// <summary>
    /// The tactic library (design catalogue <c>tactics</c>): the data of every tactic and the implemented ones. A tactic with
    /// no implementation yet is known (names in characters.json resolve) but never starts.
    /// </summary>
    public static class TacticLibrary
    {
        /// <summary>Cooldown of a tactic that runs once a match.</summary>
        public const int Once = int.MaxValue;

        /// <summary>Default cooldown (2 minutes).</summary>
        public const int DefaultCooldown = 5760;

        private const int Grow = 1 << (int)AiGoal.Grow;
        private const int Expand = 1 << (int)AiGoal.Expand;
        private const int Defend = 1 << (int)AiGoal.Defend;
        private const int Harass = 1 << (int)AiGoal.Harass;
        private const int Attack = 1 << (int)AiGoal.Attack;
        private const int Convert = 1 << (int)AiGoal.Convert;
        private const int TerrainWar = 1 << (int)AiGoal.TerrainWar;
        private const int Turtle = 1 << (int)AiGoal.Turtle;
        private const int GiveUp = 1 << (int)AiGoal.GiveUp;

        private const TacticTags Off = TacticTags.Offensive;

        private static readonly TacticInfo[] Infos =
        {
            null,
            new TacticInfo(TacticId.Assault, "assault", 1, Off, Attack, 0),
            new TacticInfo(TacticId.CombinedAssault, "combined-assault", 2, Off | TacticTags.Magic, Attack, 0),
            new TacticInfo(TacticId.Rush, "rush", 1, Off | TacticTags.Early, Attack | Harass, Once),
            new TacticInfo(TacticId.BraveRush, "brave-rush", 1, Off | TacticTags.Early, Attack | Harass, DefaultCooldown),
            new TacticInfo(TacticId.SiegeMagic, "siege-magic", 2, Off | TacticTags.Magic, Attack | TerrainWar, DefaultCooldown),
            new TacticInfo(TacticId.FirewarriorSiege, "firewarrior-siege", 3, Off, Attack, DefaultCooldown),
            new TacticInfo(TacticId.ForwardTower, "forward-tower", 2, Off | TacticTags.Cunning, Attack | Expand, DefaultCooldown),
            new TacticInfo(TacticId.TowerBreaker, "tower-breaker", 3, Off | TacticTags.Magic, Attack, DefaultCooldown),
            new TacticInfo(TacticId.PreacherInfiltration, "preacher-infiltration", 3, Off | TacticTags.Faith, Attack | Convert, DefaultCooldown),
            new TacticInfo(TacticId.HypnoStrike, "hypno-strike", 3, Off | TacticTags.Magic, Attack, DefaultCooldown),
            new TacticInfo(TacticId.AngelRelease, "angel-release", 3, Off | TacticTags.Magic, Attack, DefaultCooldown),
            new TacticInfo(TacticId.AmphibiousLanding, "amphibious-landing", 2, Off | TacticTags.Transport, Attack, DefaultCooldown),
            new TacticInfo(TacticId.BalloonDrop, "balloon-drop", 3, Off | TacticTags.Cunning | TacticTags.Transport, Attack | Harass, DefaultCooldown),
            new TacticInfo(TacticId.Bridgehead, "bridgehead", 3, Off | TacticTags.Terrain, Attack | TerrainWar, DefaultCooldown),
            new TacticInfo(TacticId.Raid, "raid", 1, TacticTags.Harass, Harass, DefaultCooldown),
            new TacticInfo(TacticId.WoodStarve, "wood-starve", 3, TacticTags.Harass | TacticTags.Economic, Harass, DefaultCooldown),
            new TacticInfo(TacticId.SpySabotage, "spy-sabotage", 3, TacticTags.Cunning, Harass | Attack, DefaultCooldown),
            new TacticInfo(TacticId.Feint, "feint", 3, TacticTags.Cunning, Attack, DefaultCooldown),
            new TacticInfo(TacticId.Decoy, "decoy", 2, TacticTags.Cunning | TacticTags.Magic, Attack | Defend, DefaultCooldown),
            new TacticInfo(TacticId.TerrainSabotage, "terrain-sabotage", 4, TacticTags.Cunning | TacticTags.Magic | TacticTags.Terrain, TerrainWar | Harass, DefaultCooldown),
            new TacticInfo(TacticId.ShamanHunt, "shaman-hunt", 4, TacticTags.Cunning | TacticTags.Magic, Attack | Harass, DefaultCooldown),
            new TacticInfo(TacticId.Turtle, "turtle", 1, TacticTags.Defensive, Turtle | Defend, DefaultCooldown),
            new TacticInfo(TacticId.BaitAmbush, "bait-ambush", 2, TacticTags.Cunning | TacticTags.Defensive, Defend | Turtle, DefaultCooldown),
            new TacticInfo(TacticId.HutAmbush, "hut-ambush", 2, TacticTags.Cunning | TacticTags.Defensive, Defend | Turtle, DefaultCooldown),
            new TacticInfo(TacticId.PreacherWall, "preacher-wall", 2, TacticTags.Defensive | TacticTags.Faith, Defend | Turtle, DefaultCooldown),
            new TacticInfo(TacticId.CounterAttack, "counter-attack", 1, Off | TacticTags.Defensive, Attack | Defend, 2880),
            new TacticInfo(TacticId.IslandCut, "island-cut", 3, TacticTags.Defensive | TacticTags.Terrain, TerrainWar | Turtle | Defend, DefaultCooldown),
            new TacticInfo(TacticId.Boom, "boom", 1, TacticTags.Economic, Grow, DefaultCooldown),
            new TacticInfo(TacticId.ConvertRace, "convert-race", 1, TacticTags.Faith | TacticTags.Economic, Convert | Grow, DefaultCooldown),
            new TacticInfo(TacticId.LastStand, "last-stand", 1, TacticTags.Reaction, GiveUp, Once),
        };

        private static readonly ITactic[] Implemented =
        {
            new AssaultTactic(), new CombinedAssaultTactic(), new RushTactic(), new BraveRushTactic(), new CounterAttackTactic(),
            new RaidTactic(), new TurtleTactic(), new BoomTactic(), new ConvertRaceTactic(),
            new SiegeMagicTactic(), new AmphibiousLandingTactic(), new HutAmbushTactic(), new PreacherWallTactic(),
            new TowerBreakerTactic(), new FirewarriorSiegeTactic(), new AngelReleaseTactic(), new BalloonDropTactic(),
            new BridgeheadTactic(), new SpySabotageTactic(), new HypnoStrikeTactic(), new PreacherInfiltrationTactic(),
            new WoodStarveTactic(), new FeintTactic(), new ShamanHuntTactic(), new TerrainSabotageTactic(), new IslandCutTactic(),
        };

        private static readonly ITactic[] ById = BuildById();

        /// <summary>Highest id + 1.</summary>
        public static int Count => Infos.Length;

        /// <summary>The data of <paramref name="id"/>, or null for <see cref="TacticId.None"/> or an unknown id.</summary>
        public static TacticInfo Info(TacticId id) => (int)id > 0 && (int)id < Infos.Length ? Infos[(int)id] : null;

        /// <summary>Its implementation, or null when it is not implemented yet.</summary>
        public static ITactic Tactic(TacticId id) => (int)id < ById.Length ? ById[(int)id] : null;

        /// <summary>The tactic named <paramref name="name"/> (catalogue id), or false.</summary>
        public static bool TryParse(string name, out TacticId id)
        {
            for (int i = 1; i < Infos.Length; i++)
            {
                if (Infos[i].Name == name)
                {
                    id = Infos[i].Id;
                    return true;
                }
            }

            id = TacticId.None;
            return false;
        }

        private static ITactic[] BuildById()
        {
            var byId = new ITactic[Infos.Length];
            for (int i = 0; i < Implemented.Length; i++)
            {
                byId[(int)Implemented[i].Id] = Implemented[i];
            }

            return byId;
        }
    }
}
