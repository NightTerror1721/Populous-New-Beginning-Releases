namespace Populous.Data.AI
{
    /// <summary>A named skill level for skirmish menus and levels (catalogue <c>skillPresets</c>): only a name for a value.</summary>
    public readonly struct AiSkillPreset
    {
        /// <summary>A preset.</summary>
        public AiSkillPreset(string id, int skill)
        {
            Id = id;
            Skill = skill;
        }

        /// <summary>Its id (<c>lowest</c>, <c>easy</c>, <c>normal</c> …).</summary>
        public string Id { get; }

        /// <summary>The skill level, 0-255.</summary>
        public int Skill { get; }
    }
}
