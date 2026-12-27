namespace Populous.Data.Ui
{
    /// <summary>Where the last, incomplete row of a page sits (Krampus: configurable, default centre).</summary>
    public enum HudRowAlign : byte
    {
        /// <summary>Centred.</summary>
        Centre = 0,

        /// <summary>Against the left edge.</summary>
        Left = 1,

        /// <summary>Against the right edge.</summary>
        Right = 2,
    }
}
