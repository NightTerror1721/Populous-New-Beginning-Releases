using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;
using Populous.Simulation.Statuses;
using Populous.Simulation.Terrain;

namespace Populous.Simulation.Pieces
{
    /// <summary>Where and for whom a selector runs.</summary>
    public readonly struct SelectorFrame
    {
        /// <summary>A frame.</summary>
        public SelectorFrame(WorldCoord centre, WorldCoord origin, TribeId tribe, EntityId exclude = default, int sizeOverride = -1)
        {
            Centre = centre;
            Origin = origin;
            Tribe = tribe;
            Exclude = exclude;
            SizeOverride = sizeOverride;
        }

        /// <summary>Centre of the area.</summary>
        public WorldCoord Centre { get; }

        /// <summary>Start of a line area.</summary>
        public WorldCoord Origin { get; }

        /// <summary>The acting tribe.</summary>
        public TribeId Tribe { get; }

        /// <summary>An entity never selected (the caster…).</summary>
        public EntityId Exclude { get; }

        /// <summary>Area size to use instead of the spec's (growing rings), or −1.</summary>
        public int SizeOverride { get; }
    }
}
