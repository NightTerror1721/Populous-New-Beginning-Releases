using System;
using Populous.Simulation.Commands;

namespace Populous.Simulation.Tribes
{
    /// <summary>
    /// The acting tribe sets how many wood units its gatherers and builders leave on every tree
    /// (<see cref="TribeEconomyState.WoodKeep"/>, clamped to 0 … <see cref="TribeEconomyState.MaxWoodKeep"/>). Not in the
    /// original (it always fells): a tribe policy any player can set, which the AI sets by skill (<c>keepPerTree</c>).
    /// </summary>
    public struct SetWoodKeepCommand : ICommand
    {
        /// <summary>Units left on every tree, 0 = fell it.</summary>
        public int Keep;

        /// <summary>A command.</summary>
        public SetWoodKeepCommand(int keep)
        {
            Keep = keep;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = Keep;

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) => Keep = (int)payload.A;
    }
}
