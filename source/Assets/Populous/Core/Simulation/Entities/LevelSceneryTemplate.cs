using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;

namespace Populous.Simulation.Entities
{
    /// <summary>
    /// A scenery placement a trigger links (plan F12.5, D7): not created at load but when the trigger fires (the original: the
    /// linked copy of a stone head, created after the first world updates, comes up out of the ground).
    /// </summary>
    public readonly struct LevelSceneryTemplate
    {
        /// <summary>A template.</summary>
        public LevelSceneryTemplate(int placement, DefinitionIndex definition, TribeId owner, WorldCoord position, Angle heading, int variant)
        {
            Placement = placement;
            Definition = definition;
            Owner = owner;
            Position = position;
            Heading = heading;
            Variant = variant;
        }

        /// <summary>Index of the placement in the level.</summary>
        public int Placement { get; }

        /// <summary>Scenery definition.</summary>
        public DefinitionIndex Definition { get; }

        /// <summary>Owner.</summary>
        public TribeId Owner { get; }

        /// <summary>Where it stands.</summary>
        public WorldCoord Position { get; }

        /// <summary>Its heading.</summary>
        public Angle Heading { get; }

        /// <summary>Its variant (a head's look record byte).</summary>
        public int Variant { get; }
    }
}
