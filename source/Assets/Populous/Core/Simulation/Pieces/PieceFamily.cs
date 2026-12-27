using System;
using System.Collections.Generic;

namespace Populous.Simulation.Pieces
{
    /// <summary>What a piece is for (plan F10, D3).</summary>
    public enum PieceFamily : byte
    {
        /// <summary>Does something (push, damage, spawn, cue…).</summary>
        Action = 0,

        /// <summary>Measures progress and says when it is met (presence, worship, timer…).</summary>
        Condition = 1,

        /// <summary>Steers an effect each turn.</summary>
        Mover = 2,

        /// <summary>An action that is also something a tribe receives and that has a look (spell charges, buildings, mana).</summary>
        Reward = 3,
    }
}
