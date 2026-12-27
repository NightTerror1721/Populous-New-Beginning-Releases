namespace Populous.Spectator
{
    /// <summary>
    /// The interest kinds the code produces (<c>director.json</c> <c>kinds[].id</c>, plan F19.7 §3.2). A kind missing from
    /// the catalog, or with weight 0, is never produced.
    /// </summary>
    public static class InterestKinds
    {
        /// <summary>A fight started (fight.started 700).</summary>
        public const string Battle = "battle";

        /// <summary>Someone joined a fight (fight.joined 701).</summary>
        public const string BattleJoined = "battle-joined";

        /// <summary>A building lost wood to damage (building.damaged 506).</summary>
        public const string BuildingDamaged = "building-damaged";

        /// <summary>A building was destroyed (building.destroyed 507).</summary>
        public const string BuildingDestroyed = "building-destroyed";

        /// <summary>A tribe completed its first building of a type (building.completed 504).</summary>
        public const string BuildingFirst = "building-first";

        /// <summary>A spell was cast (spell.cast 622; points per spell in <c>spells[]</c>).</summary>
        public const string Spell = "spell";

        /// <summary>A shaman died (shaman.died 650).</summary>
        public const string ShamanDied = "shaman-died";

        /// <summary>A shaman was reborn (shaman.reborn 651).</summary>
        public const string ShamanReborn = "shaman-reborn";

        /// <summary>A shaman was imprisoned (shaman.imprisoned 721).</summary>
        public const string ShamanImprisoned = "shaman-imprisoned";

        /// <summary>A shaman was freed (shaman.freed 722).</summary>
        public const string ShamanFreed = "shaman-freed";

        /// <summary>A person was converted (unit.converted 715).</summary>
        public const string Conversion = "conversion";

        /// <summary>A tribe started worshipping at a site (site.worship-started 634).</summary>
        public const string WorshipStarted = "worship-started";

        /// <summary>Two tribes fought for the first time (the first fight.started 700 between them).</summary>
        public const string FirstContact = "first-contact";
        /// <summary>An AI attack wave left its rally point (squad Gather/Hold → March/Ride, through <c>IAiIntentView</c>).</summary>
        public const string AttackLaunched = "attack-launched";
        /// <summary>A tribe lost 40 % of its people within a minute (<c>MatchStats</c>, PR E).</summary>
        public const string PopulationCrash = "population-crash";
        /// <summary>Another tribe took the lead (<c>MatchStats</c>, PR E).</summary>
        public const string LeadChange = "lead-change";
        /// <summary>A tribe has done half or more of the victory gargoyle's worship (<c>MatchStats</c>, plan F19.6 §9.4), every sample.</summary>
        public const string VictorySite = "victory-site";
        /// <summary>A tribe gave up (tribe.gave-up 652).</summary>
        public const string GaveUp = "gave-up";

        /// <summary>A tribe was defeated (tribe.defeated 720).</summary>
        public const string TribeDefeated = "tribe-defeated";

        /// <summary>A tribe won (tribe.won 723).</summary>
        public const string TribeWon = "tribe-won";

        /// <summary>An incident of an AI league game replayed in development mode (plan F19.7 P16); detail = its kind.</summary>
        public const string DevIncident = "dev-incident";
    }
}
