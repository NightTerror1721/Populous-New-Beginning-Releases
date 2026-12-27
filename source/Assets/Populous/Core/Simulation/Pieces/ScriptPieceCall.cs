using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Scripts;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>What a script piece is called with.</summary>
    public readonly struct ScriptPieceCall
    {
        /// <summary>A call.</summary>
        public ScriptPieceCall(EntityId effect, TribeId tribe, WorldCoord target, int ageTurns)
        {
            Effect = effect;
            Tribe = tribe;
            Target = target;
            AgeTurns = ageTurns;
        }

        /// <summary>The effect running the piece, or none (triggers).</summary>
        public EntityId Effect { get; }

        /// <summary>The tribe it acts for.</summary>
        public TribeId Tribe { get; }

        /// <summary>The effect's target point (or the watched place).</summary>
        public WorldCoord Target { get; }

        /// <summary>Turns since the effect (or the watch) started.</summary>
        public int AgeTurns { get; }
    }
}
