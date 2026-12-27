namespace Populous.AI.Parameters
{
    /// <summary>
    /// Where a parameter value comes from, lowest first (AI design, "Parameter resolution"): the highest layer that sets
    /// a value wins; resetting a layer falls back to the one below.
    /// </summary>
    public enum AiParameterLayer : byte
    {
        /// <summary><c>Content/AI/parameters.json</c>; always set.</summary>
        Default = 0,

        /// <summary>The tribe's character.</summary>
        Character = 1,

        /// <summary>The skill level 0-255 (a Value curve replaces, a Scale curve multiplies the layers below).</summary>
        Skill = 2,

        /// <summary>The running tactics (plan F15.11b-2: boom wants more huts, turtle more towers…); rebuilt when one starts or ends.</summary>
        Tactic = 3,

        /// <summary>The level data for this tribe.</summary>
        Level = 4,

        /// <summary>A Lua script at run time.</summary>
        Script = 5,
    }
}
