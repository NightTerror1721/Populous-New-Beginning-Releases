using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.UI.Info
{
    /// <summary>A click on an info popup, from <see cref="ThingInfoView.Click"/>.</summary>
    public readonly struct ThingInfoClick
    {
        /// <summary>A click.</summary>
        public ThingInfoClick(ThingInfoClickKind kind, EntityId target, EntityId unit)
        {
            Kind = kind;
            Target = target;
            Unit = unit;
            Order = -1;
            Cell = default;
        }

        /// <summary>A click on the slot of the guard post marker popup on <paramref name="cell"/>, showing <paramref name="unit"/>.</summary>
        public ThingInfoClick(ThingInfoClickKind kind, CellCoord cell, EntityId unit)
        {
            Kind = kind;
            Target = EntityId.None;
            Unit = unit;
            Order = -1;
            Cell = cell;
        }

        /// <summary>A click on order <paramref name="order"/> of person <paramref name="target"/>'s queue.</summary>
        public ThingInfoClick(ThingInfoClickKind kind, EntityId target, int order)
        {
            Kind = kind;
            Target = target;
            Unit = EntityId.None;
            Order = order;
            Cell = default;
        }

        /// <summary>What it asks for.</summary>
        public ThingInfoClickKind Kind { get; }

        /// <summary>The popup's thing (the building).</summary>
        public EntityId Target { get; }

        /// <summary>The slot's person (none for the house or the box).</summary>
        public EntityId Unit { get; }

        /// <summary>The guard post marker's cell (<see cref="ThingInfoClickKind.SelectGuards"/>).</summary>
        public CellCoord Cell { get; }

        /// <summary>The order's place in the person's queue (−1 none).</summary>
        public int Order { get; }
    }
}
