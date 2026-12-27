namespace Populous.Data.Appearance
{
    /// <summary>How the view picks one of a binding's choices for an entity (presentation only).</summary>
    public enum ModelChoiceRule
    {
        /// <summary>A hash of the entity's cell: the same hut keeps its shape, neighbours usually differ (JSON "cell").</summary>
        Cell = 0,

        /// <summary>
        /// The original's rock rule: ((x &gt;&gt; 6) + (z &gt;&gt; 6)) modulo the number of choices, x and z in map units
        /// (512 a cell), so the choice changes every eighth of a cell (JSON "position").
        /// </summary>
        Position = 1,

        /// <summary>
        /// The entity's pose picks the choice: a flying hunter's body, choice 0 flying (object 0x45), 1 diving (0x3e) (JSON "pose").
        /// </summary>
        Pose = 2,

        /// <summary>
        /// A worship site's state picks the choice (its <see cref="SiteLookDefinition"/> rule's; the permanent head: 0 the
        /// model 147, 1 the model 146 while worshipped) (JSON "site").
        /// </summary>
        Site = 3,
    }
}
