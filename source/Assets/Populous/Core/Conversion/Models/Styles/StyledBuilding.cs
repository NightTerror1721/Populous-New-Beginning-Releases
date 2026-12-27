namespace Populous.Conversion.Models.Styles
{
    /// <summary>How a building is treated by the styles.</summary>
    internal enum StyledBuilding
    {
        /// <summary>A hut: its own roof bend.</summary>
        Hut,

        /// <summary>The tower: starts from one original style, keeps windows and platform.</summary>
        Tower,

        /// <summary>The temple: its own rings.</summary>
        Temple,

        /// <summary>The spy hut: a model of ours.</summary>
        SpyHut,

        /// <summary>The other buildings.</summary>
        Other,
    }
}
