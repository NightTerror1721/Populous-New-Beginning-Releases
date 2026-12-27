namespace Populous.Data.Generation
{
    /// <summary>UI presets that fill the per-seat terrain advantage (plan F19.6 §3.7).</summary>
    public enum TerrainAdvantagePreset : byte
    {
        /// <summary>Everyone 0.</summary>
        Even = 0,

        /// <summary>Seat 1 +2.</summary>
        OneStrong = 1,

        /// <summary>Seat 1 −2.</summary>
        OneWeak = 2,

        /// <summary>+2 down to −2 across the seats.</summary>
        Ladder = 3,

        /// <summary>Set per seat.</summary>
        Custom = 4,
    }
}
