using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Commands.Debug
{
    /// <summary>Cheat (plan F8.5, D23): the acting tribe's selected carriers fetch wood for <see cref="Consumer"/> (the builders' loop). A = consumer raw.</summary>
    public struct DebugFetchWoodCommand : ICommand
    {
        /// <summary>The consumer (a debug sink).</summary>
        public EntityId Consumer;

        /// <summary>A fetch for <paramref name="consumer"/>.</summary>
        public DebugFetchWoodCommand(EntityId consumer)
        {
            Consumer = consumer;
        }

        /// <inheritdoc />
        public void Write(ref CommandPayload payload, ref CommandBlobWriter blob) => payload.A = unchecked((long)Consumer.Raw);

        /// <inheritdoc />
        public void Read(in CommandPayload payload, ReadOnlySpan<byte> blob) =>
            Consumer = EntityId.TryFromRaw(unchecked((ulong)payload.A), out EntityId id) ? id : EntityId.None;
    }
}
