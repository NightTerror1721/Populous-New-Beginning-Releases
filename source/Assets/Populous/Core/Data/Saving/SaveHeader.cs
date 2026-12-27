using System.Collections.Generic;

namespace Populous.Data.Saving
{
    /// <summary>
    /// What a save says about itself (plan F17.3 §3.4 A, §3.9): small, read alone by the Load panel without decoding the
    /// match. Player data: every field is checked when read.
    /// </summary>
    public sealed class SaveHeader
    {
        /// <summary>Largest image (minimap or screenshot) a header holds.</summary>
        public const int MaxImageBytes = 256 * 1024;

        /// <summary>Most population samples per tribe kept in the header (L7).</summary>
        public const int MaxSamples = 120;

        /// <summary>Title shown in the list (the file name by default).</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>The player's own note.</summary>
        public string Note { get; set; } = string.Empty;

        /// <summary>Manual, quick or auto.</summary>
        public SaveOrigin Origin { get; set; } = SaveOrigin.Manual;

        /// <summary>Inside a level or on the solar-system view.</summary>
        public SaveKind Kind { get; set; } = SaveKind.Level;

        /// <summary>Skirmish, campaign or single level.</summary>
        public SaveMode Mode { get; set; } = SaveMode.Skirmish;

        /// <summary>When the file was first written (UTC, .NET ticks); kept when overwritten (A9).</summary>
        public long CreatedUtcTicks { get; set; }

        /// <summary>When it was written last (UTC, .NET ticks).</summary>
        public long SavedUtcTicks { get; set; }

        /// <summary>Times the file was overwritten (A9).</summary>
        public int Overwrites { get; set; }

        /// <summary>Game time played: the match tick saved.</summary>
        public long PlayTicks { get; set; }

        /// <summary>Ticks per second of the match.</summary>
        public int TicksPerSecond { get; set; } = 48;

        /// <summary>Level id.</summary>
        public string LevelId { get; set; } = string.Empty;

        /// <summary>Level name (as the player saw it).</summary>
        public string LevelName { get; set; } = string.Empty;

        /// <summary>World look id.</summary>
        public string WorldId { get; set; } = string.Empty;

        /// <summary>Map side in cells.</summary>
        public int MapSize { get; set; }

        /// <summary>Where the map came from: <c>level:&lt;id&gt;</c> or <c>procedural:&lt;type&gt;:&lt;seed&gt;</c>.</summary>
        public string MapSource { get; set; } = string.Empty;

        /// <summary>The tribes at the saved tick (L6).</summary>
        public List<SaveTribeSummary> Tribes { get; } = new List<SaveTribeSummary>();

        /// <summary>Rules summary (L8).</summary>
        public SaveRules Rules { get; set; } = new SaveRules();

        /// <summary>The game version that wrote the save (Q3).</summary>
        public string GameVersion { get; set; } = string.Empty;

        /// <summary>
        /// Identity of the simulation code that wrote the save (empty in older saves): with the same identity and content the
        /// load checks the saved hashes; otherwise the save is converted and loads without them.
        /// </summary>
        public string Build { get; set; } = string.Empty;

        /// <summary>Fingerprint of the content the match ran with (Q3/Q4).</summary>
        public string ContentFingerprint { get; set; } = string.Empty;

        /// <summary>Mods active in the match.</summary>
        public List<SaveModInfo> Mods { get; } = new List<SaveModInfo>();

        /// <summary>World hash at the saved tick (checked on load).</summary>
        public uint WorldHash { get; set; }

        /// <summary>AI hash at the saved tick, 0 without computer players (checked on load).</summary>
        public uint AiHash { get; set; }

        /// <summary>Minimap at save time (PNG, L1), or null.</summary>
        public byte[] Minimap { get; set; }

        /// <summary>Screenshot of the game view at save time (JPG, L2), or null.</summary>
        public byte[] Screenshot { get; set; }

        /// <summary>Population over the match per tribe, tribe order as <see cref="Tribes"/>, at most <see cref="MaxSamples"/> each (L7).</summary>
        public List<int[]> PopulationSamples { get; } = new List<int[]>();
    }
}
