namespace Populous.Data.Skirmish
{
    /// <summary>What is wrong with a skirmish setup (plan F19.5.1, D6).</summary>
    public enum SkirmishIssueKind : byte
    {
        /// <summary>Fewer than two open seats.</summary>
        TooFewSeats = 0,

        /// <summary>Two open seats with the same colour.</summary>
        ColourTwice = 1,

        /// <summary>Two open seats with the same shaman design.</summary>
        ShamanTwice = 2,

        /// <summary>Two open seats on the same site.</summary>
        SiteTwice = 3,

        /// <summary>A site the map does not have.</summary>
        SiteOutOfRange = 4,

        /// <summary>Every open seat is on the same team: nobody to fight.</summary>
        NoRival = 5,

        /// <summary>A spell id the definitions do not have.</summary>
        UnknownSpell = 6,

        /// <summary>A building id the definitions do not have.</summary>
        UnknownBuilding = 7,

        /// <summary>Start mana out of range or not a multiple of the step.</summary>
        ManaOutOfRange = 8,

        /// <summary>More than one human seat (Q7).</summary>
        MoreThanOneHuman = 9,

        /// <summary>Warning: no human seat, the match is watched (P12).</summary>
        NoHuman = 10,

        /// <summary>Warning: huts are not available to a tribe, so it cannot grow.</summary>
        NoHut = 11,

        /// <summary>The seat count does not match the map's sites.</summary>
        SeatCount = 12,

        /// <summary>Start units + the shaman over the seat's max population (plan F19.6 §9.3).</summary>
        StartOverPopulation = 13,

        /// <summary>Warning: start buildings that find no room round the seat's site; <see cref="SkirmishIssue.Id"/> = how many.</summary>
        StartBaseDoesNotFit = 14,

        /// <summary>Warning: the victory gargoyle finds no dry flat clear cell far enough from every start (plan F19.6 §9.4).</summary>
        GargoyleNoSite = 15,
    }
}
