using System;
using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Levels;
using Populous.Simulation.Effects;
using Populous.Simulation.Pieces;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Triggers
{
    /// <summary>A level trigger compiled (plan F10.6): place, conditions, gates, actions, links and the worship site it watches.</summary>
    public sealed class CompiledTrigger
    {
        internal CompiledTrigger(LevelTrigger source, WorldCoord position, CompiledPiece[] conditions, int[] conditionState, int actions, EntityId site)
        {
            Source = source;
            Position = position;
            Conditions = conditions;
            ConditionState = conditionState;
            Actions = actions;
            Site = site;
        }

        /// <summary>The level's trigger.</summary>
        public LevelTrigger Source { get; }

        /// <summary>Where it stands: its place in the level, or its worship site's when the level puts it right on the site.</summary>
        public WorldCoord Position { get; }

        /// <summary>Condition pieces.</summary>
        public CompiledPiece[] Conditions { get; }

        /// <summary>Offset of each condition's block (9 progress words + state) in the state array.</summary>
        public int[] ConditionState { get; }

        /// <summary>Action list, or −1.</summary>
        public int Actions { get; }

        /// <summary>Worship site on its cell (or near it), or none.</summary>
        public EntityId Site { get; }
    }
}
