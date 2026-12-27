namespace Populous.Spectator
{
    /// <summary>What an AI squad is for, as the spectator tells it (plan F19.7 P3).</summary>
    public enum IntentSquadKind : byte
    {
        /// <summary>A wave against a target.</summary>
        Assault = 0,

        /// <summary>A small fast strike.</summary>
        Raid = 1,

        /// <summary>A wave at a beaten tribe.</summary>
        Finish = 2,

        /// <summary>It answers a threat at home.</summary>
        Defence = 3,

        /// <summary>Guard, escort or mission.</summary>
        Other = 4,
    }
}
