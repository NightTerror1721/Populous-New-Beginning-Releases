namespace Populous.AI.Influence
{
    /// <summary>One layer of a tribe's influence maps (design module influence). Control = Own − Enemy is derived.</summary>
    public enum InfluenceLayer
    {
        /// <summary>Own fighting strength.</summary>
        Own = 0,

        /// <summary>Known enemy fighting strength.</summary>
        Enemy = 1,

        /// <summary>Enemy strength spread by its reach (a flat plateau over the unit's range, then the falloff).</summary>
        Threat = 2,

        /// <summary>Hazards: recent dangerous spells (their danger radius, for their duration).</summary>
        Danger = 3,

        /// <summary>What the tribe would lose: own buildings and the wood of trees.</summary>
        Value = 4,

        /// <summary>Known enemy buildings' value (targets).</summary>
        EnemyValue = 5,
    }
}
