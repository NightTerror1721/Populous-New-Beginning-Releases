namespace Populous.Data.Definitions
{
    /// <summary>
    /// The <c>economy</c> section (plan F9, D4): placement, huts, growth bands, mana, guard posts, damage, ground,
    /// scorched land, reincarnation sites, building sites, the faces broken off buildings, dismantling, training and the fog of war's sight; any part a file leaves out keeps the original's numbers.
    /// </summary>
    public sealed class EconomyRules
    {
        /// <summary>The rules (a null part = the original's).</summary>
        public EconomyRules(PlacementLimits placement = null, HutRules huts = null, ReincarnationRules reincarnation = null, SiteRules sites = null,
            GrowthBands growthBands = null, ManaRules mana = null, GuardRules guard = null, DamageRules damage = null, GroundRules ground = null,
            ScorchRules scorch = null, FaceRules faces = null, DismantleRules dismantle = null, TrainingRules training = null,
            VisibilityRules visibility = null)
        {
            Visibility = visibility ?? VisibilityRules.Original;
            Faces = faces ?? FaceRules.Original;
            Dismantle = dismantle ?? DismantleRules.Original;
            Training = training ?? TrainingRules.Original;
            Damage = damage ?? DamageRules.Original;
            Ground = ground ?? GroundRules.Original;
            Scorch = scorch ?? ScorchRules.Original;
            GrowthBands = growthBands ?? GrowthBands.Original;
            Mana = mana ?? ManaRules.Original;
            Guard = guard ?? GuardRules.Original;
            Sites = sites ?? SiteRules.Original;
            Placement = placement ?? PlacementLimits.Original;
            Huts = huts ?? HutRules.Original;
            Reincarnation = reincarnation ?? ReincarnationRules.Original;
        }

        /// <summary>The original's numbers.</summary>
        public static EconomyRules Original { get; } = new EconomyRules();

        /// <summary>Where a plan may go.</summary>
        public PlacementLimits Placement { get; }

        /// <summary>Huts: occupants, growth, upgrade.</summary>
        public HutRules Huts { get; }

        /// <summary>The fog of war's radii (plan F13.12).</summary>
        public VisibilityRules Visibility { get; }

        /// <summary>Reincarnation sites.</summary>
        public ReincarnationRules Reincarnation { get; }

        /// <summary>Building sites: surveys, builders' work, flattening.</summary>
        public SiteRules Sites { get; }

        /// <summary>Growth time percent per population band (huts).</summary>
        public GrowthBands GrowthBands { get; }

        /// <summary>Mana per unit type and how often it is added.</summary>
        public ManaRules Mana { get; }

        /// <summary>Guard posts: area and ring.</summary>
        public GuardRules Guard { get; }

        /// <summary>Building damage meter.</summary>
        public DamageRules Damage { get; }

        /// <summary>Ground under buildings: sinking and collapse.</summary>
        public GroundRules Ground { get; }

        /// <summary>Scorched land under destroyed buildings.</summary>
        public ScorchRules Scorch { get; }

        /// <summary>The faces broken off buildings: how they fly.</summary>
        public FaceRules Faces { get; }

        /// <summary>Braves taking a building apart.</summary>
        public DismantleRules Dismantle { get; }

        /// <summary>Training buildings: cost, mana share, refund (plan F11.6).</summary>
        public TrainingRules Training { get; }

        /// <summary>Same numbers in every part.</summary>
        public bool SameAs(EconomyRules other) =>
            other != null && Placement.Equals(other.Placement) && Huts.Equals(other.Huts) && Reincarnation.SameAs(other.Reincarnation) && Sites.Equals(other.Sites)
            && GrowthBands.Equals(other.GrowthBands) && Mana.Equals(other.Mana) && Guard.Equals(other.Guard)
            && Damage.Equals(other.Damage) && Ground.Equals(other.Ground) && Scorch.Equals(other.Scorch)
            && Faces.Equals(other.Faces) && Dismantle.Equals(other.Dismantle) && Training.SameAs(other.Training);

        /// <inheritdoc />
        public override string ToString() => "economy rules";
    }
}
