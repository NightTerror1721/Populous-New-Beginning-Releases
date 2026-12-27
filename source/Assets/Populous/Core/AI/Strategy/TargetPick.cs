namespace Populous.AI.Strategy
{
    /// <summary>How the strategist turns target weights into odds (design module <c>strategist</c>, Target odds).</summary>
    public enum TargetPick : byte
    {
        /// <summary>Chance = the AI's score x weight / 50.</summary>
        Auto = 0,

        /// <summary>Chance = the weight alone.</summary>
        Fixed = 1,
    }
}
