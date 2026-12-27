namespace Populous.AI.Strategy
{
    /// <summary>What a tribe does when attacked (design module <c>character</c>, Reactions; parameter <c>whenAttacked</c>).</summary>
    public enum AttackReaction : byte
    {
        /// <summary>Defend, then strike the attacker for a while once the attack is over.</summary>
        CounterAttack = 0,

        /// <summary>Turtle while attacked.</summary>
        Turtle = 1,

        /// <summary>Raid the weakest other enemy while attacked and for a while after (the attacker if there is no other).</summary>
        RetaliateElsewhere = 2,

        /// <summary>Run to safety; turtles until base relocation exists.</summary>
        Flee = 3,

        /// <summary>Nothing beyond the threat answers.</summary>
        Ignore = 4,
    }
}
