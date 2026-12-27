using System;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// A tribe colour (plan F19.4, D2): an id ("maroon"), the localization key of its name and a ramp of 8 shades from dark
    /// to light (0xRRGGBB). Every tribe-coloured pixel of the original art is one shade of its owner's ramp; shade 6 is the
    /// colour the UI uses for the tribe. Immutable.
    /// </summary>
    public sealed class TribeColourDefinition : IEquatable<TribeColourDefinition>
    {
        /// <summary>Shades in a ramp.</summary>
        public const int Shades = 8;

        /// <summary>The shade the UI uses (scanner, globe, messages…).</summary>
        public const int UiShade = 6;

        private readonly uint[] _ramp;

        /// <summary>A colour.</summary>
        /// <exception cref="ArgumentException">Empty id or name key, a ramp that is not 8 shades, or a shade above 0xFFFFFF.</exception>
        public TribeColourDefinition(string id, string nameKey, uint[] rampRgb)
        {
            if (string.IsNullOrEmpty(id))
            {
                throw new ArgumentException("a colour needs an id", nameof(id));
            }

            if (string.IsNullOrEmpty(nameKey))
            {
                throw new ArgumentException("colour " + id + ": empty name key", nameof(nameKey));
            }

            if (rampRgb == null || rampRgb.Length != Shades)
            {
                throw new ArgumentException("colour " + id + ": a ramp has " + Shades + " shades", nameof(rampRgb));
            }

            _ramp = new uint[Shades];
            for (int k = 0; k < Shades; k++)
            {
                if (rampRgb[k] > 0xFFFFFF)
                {
                    throw new ArgumentException("colour " + id + ": shade " + k + " is not 0xRRGGBB", nameof(rampRgb));
                }

                _ramp[k] = rampRgb[k];
            }

            Id = id;
            NameKey = nameKey;
        }

        /// <summary>Content id ("blue", "maroon", or a mod's).</summary>
        public string Id { get; }

        /// <summary>Localization key of the name ("colours.maroon").</summary>
        public string NameKey { get; }

        /// <summary>The colour the UI uses: shade <see cref="UiShade"/>.</summary>
        public uint UiRgb => _ramp[UiShade];

        /// <summary>Shade <paramref name="k"/> (0 dark … 7 light) as 0xRRGGBB.</summary>
        public uint Shade(int k)
        {
            if ((uint)k >= Shades)
            {
                throw new ArgumentOutOfRangeException(nameof(k), k, "a shade is 0.." + (Shades - 1));
            }

            return _ramp[k];
        }

        public bool Equals(TribeColourDefinition other)
        {
            if (other == null || Id != other.Id || NameKey != other.NameKey)
            {
                return false;
            }

            for (int k = 0; k < Shades; k++)
            {
                if (_ramp[k] != other._ramp[k])
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object obj) => Equals(obj as TribeColourDefinition);

        public override int GetHashCode() => (Id.GetHashCode() * 31) ^ (int)_ramp[UiShade];
    }
}
