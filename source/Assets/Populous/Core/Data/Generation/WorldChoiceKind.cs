namespace Populous.Data.Generation
{
    /// <summary>How the world (look) of a generated map is chosen (plan F19.6 §3.8).</summary>
    public enum WorldChoiceKind : byte
    {
        /// <summary>Seeded pick in the map type's world group.</summary>
        Auto = 0,

        /// <summary>Seeded pick among every world.</summary>
        Any = 1,

        /// <summary>One given world.</summary>
        Fixed = 2,
    }
}
