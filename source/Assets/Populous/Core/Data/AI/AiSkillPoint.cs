namespace Populous.Data.AI
{
    /// <summary>One anchor of a skill curve: at skill <see cref="Skill"/> the curve is <see cref="Value"/>.</summary>
    public readonly struct AiSkillPoint
    {
        /// <summary>An anchor.</summary>
        public AiSkillPoint(int skill, int value)
        {
            Skill = skill;
            Value = value;
        }

        /// <summary>The skill level, 0-255.</summary>
        public int Skill { get; }

        /// <summary>The value there (parameter unit for Value curves, percent for Scale curves).</summary>
        public int Value { get; }
    }
}
