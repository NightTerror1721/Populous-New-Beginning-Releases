namespace Populous.Data.AI
{
    /// <summary>What the integer value of an AI parameter means (plan F15.2; every value is an <c>int</c>).</summary>
    public enum AiParameterType : byte
    {
        /// <summary>A plain count or amount.</summary>
        Integer = 0,

        /// <summary>0 = false, 1 = true.</summary>
        Bool = 1,

        /// <summary>Percent (100 = neutral or all).</summary>
        Percent = 2,

        /// <summary>Simulation ticks.</summary>
        Ticks = 3,

        /// <summary>AI turns (one turn = <c>aiTurnTicks</c> ticks).</summary>
        Turns = 4,

        /// <summary>Map cells.</summary>
        Cells = 5,
    }
}
