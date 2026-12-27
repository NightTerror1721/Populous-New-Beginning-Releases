using System;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Simulation.Selection;

namespace Populous.Simulation.Commands.Selection
{
    /// <summary>
    /// "selection.area" (plan F6.2, D5): the acting tribe selects its units inside a box on the ground, from the corner
    /// where the drag started, by the diagonal to the current ground point, aligned with the camera heading. The handler
    /// builds the <see cref="GroundBox"/> (sides clamped by the rules). A = corner (raw x, z packed), B = diagonal (raw x,
    /// z packed), C = heading in steps, D = mode (Replace or Add).
    /// </summary>
    public struct SelectAreaCommand : ICommand
    {
        /// <summary>Where the drag started.</summary>
        public WorldCoord Corner;

        /// <summary>From the corner to the current ground point (the shortest wrapped offset).</summary>
        public WorldOffset Diagonal;

        /// <summary>The camera heading the box is aligned with.</summary>
        public Angle Heading;

        /// <summary>Replace or Add (Ctrl).</summary>
        public SelectionMode Mode;

        /// <summary>Set by <see cref="Read"/> when the heading field was outside 0 … 2047.</summary>
        public bool HeadingCorrupt;

        /// <summary>A command.</summary>
        public SelectAreaCommand(WorldCoord corner, WorldOffset diagonal, Angle heading, SelectionMode mode)
        {
            Corner = corner;
            Diagonal = diagonal;
            Heading = heading;
            Mode = mode;
            HeadingCorrupt = false;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob)
        {
            payload.A = SelectionCommandFields.Pack(Corner.RawX, Corner.RawZ);
            payload.B = SelectionCommandFields.Pack(Diagonal.RawX, Diagonal.RawZ);
            payload.C = Heading.Steps;
            payload.D = (long)Mode;
        }

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob)
        {
            Corner = SelectionCommandFields.ReadCoord(payload.A);
            Diagonal = WorldOffset.FromRaw(SelectionCommandFields.High(payload.B), SelectionCommandFields.Low(payload.B));
            HeadingCorrupt = payload.C < 0 || payload.C > Angle.StepMask;
            Heading = Angle.FromSteps(unchecked((int)payload.C));
            Mode = SelectionCommandFields.ReadMode(payload.D);
        }
    }
}
