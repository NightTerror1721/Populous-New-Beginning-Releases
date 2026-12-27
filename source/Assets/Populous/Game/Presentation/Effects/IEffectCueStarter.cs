using Populous.Core.Spatial;
using Populous.Simulation;
using Populous.Simulation.Pieces;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Effects
{
    /// <summary>Starts the visuals of a cue (the renderers that play cues of their own, such as a shot's smoke puffs, go through it).</summary>
    internal interface IEffectCueStarter
    {
        /// <summary>
        /// Starts every visual of <paramref name="cue"/> at <paramref name="at"/>, <paramref name="height"/> above the ground, on
        /// <paramref name="target"/> when one follows it; <paramref name="status"/> = the status shown (−1: none),
        /// <paramref name="param"/> = the cue's param.
        /// </summary>
        void StartCue(IWorldView world, PieceContent content, string cue, EntityId target, WorldCoord at, int height, long turn, int status, int param);

        /// <summary>Plays only the sound of <paramref name="recipe"/> once at <paramref name="at"/> (a shot's launch).</summary>
        void PlayCueSound(IWorldView world, EffectCueRecipe recipe, WorldCoord at);
    }
}
