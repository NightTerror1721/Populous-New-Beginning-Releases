namespace Populous.AI.Operations
{
    /// <summary>How a <see cref="DefencePost"/> is kept (plan F15.7b).</summary>
    public enum DefencePostMode : byte
    {
        /// <summary>The AI manages it: it may move, resize or drop it when the plan changes.</summary>
        Auto = 0,

        /// <summary>Kept and remade while possible.</summary>
        Keep = 1,

        /// <summary>Staffed once, never remade.</summary>
        Once = 2,
    }
}
