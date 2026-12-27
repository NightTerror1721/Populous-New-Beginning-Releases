using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Effects;

namespace Populous.Simulation.Pieces
{
    /// <summary>An action that a tribe receives and that has a look (plan F10.7).</summary>
    public interface IRewardPiece : IActionPiece
    {
        /// <summary>How the reward shows (icon, count, whether the site previews it).</summary>
        RewardLook Look(ReadOnlySpan<int> args);
    }
}
