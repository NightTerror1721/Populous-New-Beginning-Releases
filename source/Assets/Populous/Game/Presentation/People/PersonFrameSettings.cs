using Populous.Core.Identity;
using Populous.Presentation.Entities;
using Populous.Simulation;

namespace Populous.Presentation.People
{
    /// <summary>What every person of a frame shares (plan F18.1 P6): camera, time, viewer and scale.</summary>
    public struct PersonFrameSettings
    {
        /// <summary>The camera of the frame.</summary>
        public CameraFrame Camera;

        /// <summary>Completed ticks of the match (<see cref="IWorldView.Tick"/>).</summary>
        public long Tick;

        /// <summary>The runner's blend into the next tick, 0 … 1.</summary>
        public float Alpha;

        /// <summary>Ticks a game turn of the match's converter (whirlwind and hunter slides).</summary>
        public int TicksPerUnit;

        /// <summary>The tribe of the player watching (neutral: sees everything as its own).</summary>
        public TribeId Viewer;

        /// <summary>World units per height unit.</summary>
        public float UnitsPerHeight;

        /// <summary>The settings of <paramref name="world"/> seen by <paramref name="camera"/>.</summary>
        public static PersonFrameSettings Of(IWorldView world, in CameraFrame camera, float alpha, TribeId viewer, float unitsPerHeight) =>
            new PersonFrameSettings
            {
                Camera = camera,
                Tick = world.Tick,
                Alpha = alpha,
                TicksPerUnit = world.Definitions.Converter.TicksPerUnit,
                Viewer = viewer,
                UnitsPerHeight = unitsPerHeight,
            };
    }
}
