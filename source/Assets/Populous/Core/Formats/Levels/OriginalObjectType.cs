namespace Populous.Formats.Levels
{
    /// <summary>Object types of the original (<c>T_*</c>, Script4 values).</summary>
    public enum OriginalObjectType : byte
    {
        /// <summary>Empty record (T_TYPE_NONE).</summary>
        None = 0,

        /// <summary>T_PERSON.</summary>
        Person = 1,

        /// <summary>T_BUILDING.</summary>
        Building = 2,

        /// <summary>T_CREATURE.</summary>
        Creature = 3,

        /// <summary>T_VEHICLE.</summary>
        Vehicle = 4,

        /// <summary>T_SCENERY.</summary>
        Scenery = 5,

        /// <summary>T_GENERAL (lights, discoveries, triggers…).</summary>
        General = 6,

        /// <summary>T_EFFECT.</summary>
        Effect = 7,

        /// <summary>T_SHOT.</summary>
        Shot = 8,

        /// <summary>T_SHAPE (building plans).</summary>
        Shape = 9,

        /// <summary>T_INTERNAL.</summary>
        Internal = 10,

        /// <summary>T_SPELL.</summary>
        Spell = 11,
    }
}
