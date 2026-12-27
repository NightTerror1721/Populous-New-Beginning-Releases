namespace Populous.Presentation.Effects
{
    /// <summary>Which visual style a recipe entry belongs to (plan F10, D13, Q9).</summary>
    public enum EffectStyle : byte
    {
        /// <summary>Drawn in both styles.</summary>
        Any = 0,

        /// <summary>Only in the Original style.</summary>
        Original = 1,

        /// <summary>Only in the Enhanced style.</summary>
        Enhanced = 2,
    }
}
