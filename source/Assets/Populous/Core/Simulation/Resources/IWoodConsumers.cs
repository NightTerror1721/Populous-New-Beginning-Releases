using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.Simulation.Resources
{
    /// <summary>
    /// Whoever needs wood (plan F8, D16): the port the wood loops deliver to. F8 ships <see cref="DebugWoodConsumers"/>;
    /// F9.4 registers plans and buildings. Results in a deterministic order (by id). No allocation.
    /// </summary>
    public interface IWoodConsumers
    {
        /// <summary>The consumers of <paramref name="tribe"/> within <paramref name="radiusUnits"/> (each axis) of <paramref name="around"/> that need wood; how many were written.</summary>
        int Find(TribeId tribe, WorldCoord around, int radiusUnits, Span<WoodConsumerInfo> dest);

        /// <summary>
        /// Units <paramref name="consumer"/> still needs from gatherers (cost − stored − incoming, less what lies at its door
        /// for a building); 0 when gone or full.
        /// </summary>
        int NeedOf(EntityId consumer);

        /// <summary>
        /// Units its own fetchers still bring in (a building site: up to its starting wood on a plan, its cost after; the
        /// wood at its door is theirs to fetch). Equal to <see cref="NeedOf"/> for other consumers.
        /// </summary>
        int FetchNeedOf(EntityId consumer);

        /// <summary>The consumer's info; false when it is gone.</summary>
        bool TryGetInfo(EntityId consumer, out WoodConsumerInfo info);

        /// <summary>Carriers heading to <paramref name="consumer"/> bring <paramref name="units"/> more (negative when one gives up).</summary>
        void AddIncoming(EntityId consumer, int units);

        /// <summary>Hands <paramref name="units"/> of <paramref name="tribe"/>'s wood over; returns the units taken.</summary>
        int Deliver(EntityId consumer, TribeId tribe, int units);

        /// <summary>Sets the consumer's "no wood around" flag.</summary>
        void SetNoWood(EntityId consumer, bool value);
    }
}
