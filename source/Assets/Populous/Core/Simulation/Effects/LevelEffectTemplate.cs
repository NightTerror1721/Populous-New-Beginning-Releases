using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Effects
{
    /// <summary>An effect placement a trigger links: spawned when the trigger fires (plan F10.6), not at load.</summary>
    public readonly struct LevelEffectTemplate
    {
        /// <summary>A template.</summary>
        public LevelEffectTemplate(int placement, int effect, TribeId owner, WorldCoord position, WorldCoord target)
        {
            Placement = placement;
            Effect = effect;
            Owner = owner;
            Position = position;
            Target = target;
        }

        /// <summary>Index of the placement in the level.</summary>
        public int Placement { get; }

        /// <summary>Effect index.</summary>
        public int Effect { get; }

        /// <summary>Owner.</summary>
        public TribeId Owner { get; }

        /// <summary>Where it was placed (the origin).</summary>
        public WorldCoord Position { get; }

        /// <summary>Its target (the placement's target, or its position).</summary>
        public WorldCoord Target { get; }
    }
}
