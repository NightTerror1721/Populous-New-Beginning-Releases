namespace Populous.Simulation.Definitions
{
    /// <summary>A scenery definition in simulation units.</summary>
    public readonly struct SceneryStats
    {
        internal SceneryStats(string id, int woodUnits, int woodGrowth, int dormantTurns, Data.Definitions.SceneryRoles roles, int mapShadow = 0,
            Data.Definitions.WorshipSiteDefinition worship = null, int height = 0)
        {
            Height = height;
            Worship = worship;
            MapShadow = mapShadow;
            Id = id;
            Wood = woodUnits;
            WoodGrowth = woodGrowth;
            DormantTurns = dormantTurns;
            Roles = roles;
        }

        /// <summary>Top of its model above its point (height units; 0 = unknown): flyers keep clear of it.</summary>
        public int Height { get; }

        /// <summary>The definition's id ("tree-1").</summary>
        public string Id { get; }

        /// <summary>Wood units it holds when fully grown (plan F8, D17); 0 when it holds none.</summary>
        public int Wood { get; }

        /// <summary>Growth points per growth step.</summary>
        public int WoodGrowth { get; }

        /// <summary>Turns before a depleted tree grows back; 0 = never.</summary>
        public int DormantTurns { get; }

        /// <summary>Tree, pile, edible, stare target.</summary>
        public Data.Definitions.SceneryRoles Roles { get; }

        /// <summary>How people worship here (plan F12.5), or null when it is not a worship site.</summary>
        public Data.Definitions.WorshipSiteDefinition Worship { get; }

        /// <summary>Ground shadow added to its cell (definition <c>mapShadow</c>, 0 … 15).</summary>
        public int MapShadow { get; }
    }
}
