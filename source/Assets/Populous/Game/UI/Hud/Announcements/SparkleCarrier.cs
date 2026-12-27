namespace Populous.UI.Hud.Announcements
{
    /// <summary>Where a sparkle script's carrier (the point they steer to) starts.</summary>
    public enum SparkleCarrier : byte
    {
        /// <summary>At the screen's top-left (not set: the companion's spray heads there).</summary>
        Corner = 0,

        /// <summary>At the origin.</summary>
        Origin = 1,

        /// <summary>At the screen centre.</summary>
        ScreenCentre = 2,

        /// <summary>A 32nd of the screen width right of the origin, halfway down between origin and target.</summary>
        BesideOrigin = 3,
    }
}
