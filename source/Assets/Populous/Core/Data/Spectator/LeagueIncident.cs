namespace Populous.Data.Spectator
{
    /// <summary>
    /// One incident of an AI league game (Tools/AiLeague detect, plan F19.7 P16): when, what (index into
    /// <see cref="LeagueIncidentFile.Kinds"/>), how bad (0 … 3), whose tribe (raw, 0 = none) and where (cells, -1 = nowhere).
    /// </summary>
    public readonly struct LeagueIncident
    {
        /// <summary>An incident at <paramref name="tick"/>.</summary>
        public LeagueIncident(long tick, int kind, int severity, int tribe, int cellX, int cellZ)
        {
            Tick = tick;
            Kind = kind;
            Severity = severity;
            Tribe = tribe;
            CellX = cellX;
            CellZ = cellZ;
        }

        /// <summary>Highest severity (a crash, a unit stuck for minutes).</summary>
        public const int MaxSeverity = 3;

        /// <summary>The tick it was seen at (0 for a whole-game finding).</summary>
        public long Tick { get; }

        /// <summary>Index into the file's kind names.</summary>
        public int Kind { get; }

        /// <summary>0 (note) … <see cref="MaxSeverity"/>.</summary>
        public int Severity { get; }

        /// <summary>The tribe's raw id, 0 when none.</summary>
        public int Tribe { get; }

        /// <summary>East cell, -1 when the incident has no place.</summary>
        public int CellX { get; }

        /// <summary>North cell, -1 when the incident has no place.</summary>
        public int CellZ { get; }

        /// <summary>True when it happened somewhere.</summary>
        public bool HasCell => CellX >= 0 && CellZ >= 0;
    }
}
