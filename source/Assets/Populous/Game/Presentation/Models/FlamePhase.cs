using Populous.Data.Appearance;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Models
{
    /// <summary>
    /// The frame an entity's animated flame faces start from: the original's fire scenery keeps a frame of its own, so two
    /// fires side by side flicker out of step, while every building shows the turn's frame. The phase is a stable hash of the
    /// id (index and generation), so a fire keeps its phase while it lives and a new fire in a reused slot gets a new one.
    /// Presentation only; no allocation.
    /// </summary>
    public static class FlamePhase
    {
        /// <summary>The phase of <paramref name="id"/>: 0 … <paramref name="frames"/> − 1 (0 when there are no frames).</summary>
        public static int For(EntityId id, int frames)
        {
            if (frames <= 1)
            {
                return 0;
            }

            // A 32-bit mix (Murmur3's finaliser) of index and generation: neighbouring slots land far apart.
            uint h = unchecked((uint)id.Index * 0x9E3779B1u) ^ (uint)id.Generation;
            h ^= h >> 16;
            h = unchecked(h * 0x85EBCA6Bu);
            h ^= h >> 13;
            h = unchecked(h * 0xC2B2AE35u);
            h ^= h >> 16;
            return (int)(h % (uint)frames);
        }

        /// <summary>The phase a look gives <paramref name="id"/>: its own for <see cref="ModelFlamePhase.PerEntity"/>, else 0.</summary>
        public static int For(ModelFlamePhase rule, EntityId id, int frames) =>
            rule == ModelFlamePhase.PerEntity ? For(id, frames) : 0;
    }
}
