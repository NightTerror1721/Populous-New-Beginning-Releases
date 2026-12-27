namespace Populous.Simulation.Buildings
{
    /// <summary>What <see cref="SiteSurvey"/> found (plan F9.7).</summary>
    public struct SiteSurveyResult
    {
        /// <summary>The needs.</summary>
        public SiteNeeds Needs;

        /// <summary>Wood units still to come.</summary>
        public int WoodNeed;

        /// <summary>Level points off their target by more than 1.</summary>
        public int LevelPoints;

        /// <summary>Pieces of scenery on body cells.</summary>
        public int ClearTargets;

        /// <summary>Of them, trees.</summary>
        public int Trees;

        /// <summary>Own people on body cells, not the site's builders.</summary>
        public int OwnPeople;

        /// <summary>The site's own builders on body cells.</summary>
        public int OwnBuilders;

        /// <summary>True when nothing but wood and the builders' stepping off is missing: the crew can get ready.</summary>
        public readonly bool Clear => (Needs & ~(SiteNeeds.Wood | SiteNeeds.Builders)) == SiteNeeds.None;

        /// <summary>True when nothing but wood is missing.</summary>
        public readonly bool OnlyWood => (Needs & ~SiteNeeds.Wood) == SiteNeeds.None;
    }
}
