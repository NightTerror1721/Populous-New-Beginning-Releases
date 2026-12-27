using System;
using Populous.Core.Identity;

namespace Populous.Simulation.Pieces
{
    /// <summary>An entity id kept in two state words of a piece.</summary>
    internal static class PieceStateIds
    {
        /// <summary>The id in words <paramref name="at"/> and <paramref name="at"/> + 1 (none when they hold none).</summary>
        internal static EntityId Read(Span<int> state, int at) =>
            EntityId.TryFromRaw((uint)state[at] | ((ulong)(uint)state[at + 1] << 32), out EntityId id) ? id : EntityId.None;

        /// <summary>Keeps <paramref name="id"/> in words <paramref name="at"/> and <paramref name="at"/> + 1.</summary>
        internal static void Write(Span<int> state, int at, EntityId id)
        {
            ulong raw = id.Raw;
            state[at] = (int)(uint)raw;
            state[at + 1] = (int)(uint)(raw >> 32);
        }
    }
}
