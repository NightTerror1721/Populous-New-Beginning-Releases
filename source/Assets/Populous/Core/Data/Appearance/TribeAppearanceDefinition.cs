using System;
using Populous.Core.Identity;
using Populous.Data.Looks;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// A tribe's default look (ARCHITECTURE §3.10, plan F19.4): its colour, shaman design and building style, which a level
    /// or the match setup may change (<see cref="TribeLookResolver"/>). Its name and UI colour come from the colour.
    /// </summary>
    public sealed class TribeAppearanceDefinition : IEquatable<TribeAppearanceDefinition>
    {
        /// <summary>A tribe's default look.</summary>
        /// <exception cref="ArgumentException">Neutral tribe, or no look.</exception>
        public TribeAppearanceDefinition(TribeId tribe, TribeLook defaultLook)
        {
            if (tribe.IsNeutral)
            {
                throw new ArgumentException("neutral has no tribe appearance", nameof(tribe));
            }

            if (defaultLook.IsNone)
            {
                throw new ArgumentException("tribe " + tribe.Raw + ": no default look", nameof(defaultLook));
            }

            Tribe = tribe;
            DefaultLook = defaultLook;
        }

        /// <summary>The tribe (1-8).</summary>
        public TribeId Tribe { get; }

        /// <summary>Its look unless the level or the setup change it.</summary>
        public TribeLook DefaultLook { get; }

        /// <inheritdoc />
        public bool Equals(TribeAppearanceDefinition other) => other != null && Tribe == other.Tribe && DefaultLook.Equals(other.DefaultLook);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as TribeAppearanceDefinition);

        /// <inheritdoc />
        public override int GetHashCode() => Tribe.Raw;
    }
}
