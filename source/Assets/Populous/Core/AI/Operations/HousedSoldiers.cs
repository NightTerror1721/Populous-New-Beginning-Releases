namespace Populous.AI.Operations
{
    /// <summary>Which soldiers may sit in huts (design module <c>economy</c>, parameter <c>housedSoldiers</c>).</summary>
    public enum HousedSoldiers : byte
    {
        /// <summary>Only braves use huts.</summary>
        None = 0,

        /// <summary>Any idle soldier not reserved by a task.</summary>
        Idle = 1,

        /// <summary>Only between attack waves (the Military manager, F15.8; until then as <see cref="Idle"/>).</summary>
        Waves = 2,

        /// <summary>As <see cref="Idle"/>; when an attack enters the defence radius Defence brings every hidden soldier out at once (hut-ambush, F15.11b-3).</summary>
        Ambush = 3,
    }
}
