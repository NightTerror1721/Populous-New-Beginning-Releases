using System;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The player switches its training mana on or off (the 1.5's training toggle): off, its training buildings take no mana
    /// and give back what they hold.
    /// </summary>
    public struct SetTrainingCommand : ICommand
    {
        /// <summary>True = training on.</summary>
        public bool On;

        /// <summary>A command.</summary>
        public SetTrainingCommand(bool on)
        {
            On = on;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = On ? 1 : 0;

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) => On = payload.A != 0;
    }
}
