using System;
using Populous.Simulation.Orders;

namespace Populous.UI.Info
{
    /// <summary>
    /// The icon an order kind shows in a person's popup. Data: a new order kind only adds an entry.
    /// </summary>
    [Serializable]
    public sealed class OrderIcon
    {
        /// <summary>The order kind.</summary>
        public OrderKind Kind;

        /// <summary>Sprite name of its icon.</summary>
        public string Icon;

        /// <summary>Sprite name when the target asks for the second icon (null or empty: <see cref="Icon"/>).</summary>
        public string AlternateIcon;

        /// <summary>An empty entry (for the serializer).</summary>
        public OrderIcon()
        {
        }

        /// <summary>An entry for <paramref name="kind"/>.</summary>
        public OrderIcon(OrderKind kind, string icon, string alternateIcon = null)
        {
            Kind = kind;
            Icon = icon;
            AlternateIcon = alternateIcon;
        }
    }
}
