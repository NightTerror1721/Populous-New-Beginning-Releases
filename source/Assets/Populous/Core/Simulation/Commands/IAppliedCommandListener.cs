using System;

namespace Populous.Simulation.Commands
{
    /// <summary>Told about every command actually applied, simulation and session alike, in order. The replay recorder (F4.7) is one.</summary>
    public interface IAppliedCommandListener
    {
        /// <summary><paramref name="record"/> was applied; <paramref name="blob"/> is only valid during the call.</summary>
        void OnApplied(in CommandRecord record, ReadOnlySpan<byte> blob);
    }
}
