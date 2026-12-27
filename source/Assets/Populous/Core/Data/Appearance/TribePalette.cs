using System;
using Populous.Core.Identity;
using Populous.Data.Looks;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// The colour of every tribe of a match, resolved from its looks (plan F19.4.5): what every view that shows a tribe colour
    /// (HUD, scanner, globe, messages, popups, effects) reads instead of tables by tribe index. The original's tables give each
    /// place its own shade of the 4 classic colours (spell bar: blue 6, red 4, yellow 4, green 2); a place keeps those shades
    /// while the tribe has a classic colour (<see cref="ClassicIndex"/>), any other colour takes the place's own shade.
    /// </summary>
    public sealed class TribePalette
    {
        /// <summary>The ids of the 4 classic colours, in the original's tribe order (art, HUD boxes and tables are drawn in them).</summary>
        public static readonly string[] ClassicIds = { "blue", "red", "yellow", "green" };

        /// <summary>The classic colours' UI shade (in the original: palette 222, 244, 236, 226: the spell and training
        /// bars).</summary>
        public static readonly int[] ClassicUiShades = { 6, 4, 4, 2 };

        private readonly TribeColourDefinition[] _byRaw;
        private readonly TribeColourDefinition[] _classics;
        private readonly int[] _classic;

        /// <summary>
        /// A palette; <paramref name="byRaw"/> is indexed by raw tribe id (0 = neutral, never read), nulls allowed;
        /// <paramref name="classics"/> the 4 classic colours in <see cref="ClassicIds"/> order (null or missing entries allowed: the
        /// art recoloured from them is left as drawn).
        /// </summary>
        /// <exception cref="ArgumentException">Not one entry per owner.</exception>
        public TribePalette(TribeColourDefinition[] byRaw, TribeColourDefinition[] classics = null)
        {
            if (byRaw == null || byRaw.Length != TribeId.MaxTribes + 1)
            {
                throw new ArgumentException("one entry per owner (0 … " + TribeId.MaxTribes + ")", nameof(byRaw));
            }

            _byRaw = (TribeColourDefinition[])byRaw.Clone();
            _byRaw[0] = null;
            _classics = new TribeColourDefinition[ClassicIds.Length];
            for (int i = 0; i < _classics.Length && classics != null && i < classics.Length; i++)
            {
                _classics[i] = classics[i];
            }

            _classic = new int[_byRaw.Length];
            for (int i = 0; i < _byRaw.Length; i++)
            {
                _classic[i] = _byRaw[i] != null ? ClassicIndexOf(_byRaw[i].Id) : -1;
            }
        }

        /// <summary>The palette of <paramref name="looks"/>; a look whose colour is not in <paramref name="colours"/> has none.</summary>
        /// <exception cref="ArgumentNullException">No looks or no colours.</exception>
        public static TribePalette Of(MatchTribeLooks looks, TribeColours colours)
        {
            if (looks == null)
            {
                throw new ArgumentNullException(nameof(looks));
            }

            if (colours == null)
            {
                throw new ArgumentNullException(nameof(colours));
            }

            var byRaw = new TribeColourDefinition[TribeId.MaxTribes + 1];
            for (int index = 0; index < TribeId.MaxTribes; index++)
            {
                TribeId tribe = TribeId.FromIndex(index);
                if (colours.TryGet(looks.Get(tribe).ColourId, out TribeColourDefinition colour))
                {
                    byRaw[tribe.Raw] = colour;
                }
            }

            var classics = new TribeColourDefinition[ClassicIds.Length];
            for (int i = 0; i < classics.Length; i++)
            {
                colours.TryGet(ClassicIds[i], out classics[i]);
            }

            return new TribePalette(byRaw, classics);
        }

        /// <summary>0–3 for the classic colour ids (<see cref="ClassicIds"/>), else −1.</summary>
        public static int ClassicIndexOf(string colourId)
        {
            for (int i = 0; i < ClassicIds.Length; i++)
            {
                if (string.Equals(ClassicIds[i], colourId, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Classic colour <paramref name="index"/> (0–3, <see cref="ClassicIds"/>), or null when the colours lack it.</summary>
        public TribeColourDefinition Classic(int index) => (uint)index < (uint)_classics.Length ? _classics[index] : null;

        /// <summary>The colour of <paramref name="tribe"/>, or null (neutral, or not resolved).</summary>
        public TribeColourDefinition ColourOf(TribeId tribe) => tribe.Raw <= TribeId.MaxTribes ? _byRaw[tribe.Raw] : null;

        /// <summary>0–3 when <paramref name="tribe"/> has a classic colour (which one), else −1.</summary>
        public int ClassicIndex(TribeId tribe) => tribe.Raw <= TribeId.MaxTribes ? _classic[tribe.Raw] : -1;

        /// <summary>Shade <paramref name="shade"/> (0 dark … 7 light) of <paramref name="tribe"/>'s colour as 0xRRGGBB; false without one.</summary>
        public bool TryShade(TribeId tribe, int shade, out uint rgb)
        {
            TribeColourDefinition colour = ColourOf(tribe);
            rgb = colour != null ? colour.Shade(shade) : 0u;
            return colour != null;
        }

        /// <summary>
        /// The colour a place shows for <paramref name="tribe"/>: its classic colour's shade from <paramref name="classicShades"/>
        /// (one per classic colour) or, for any other colour, <paramref name="otherShade"/>; false without a colour.
        /// </summary>
        public bool TryPlace(TribeId tribe, ReadOnlySpan<int> classicShades, int otherShade, out uint rgb)
        {
            int classic = ClassicIndex(tribe);
            int shade = classic >= 0 && classic < classicShades.Length ? classicShades[classic] : otherShade;
            return TryShade(tribe, shade, out rgb);
        }

        /// <summary>The tribe's UI colour (bars, names, markers): <see cref="ClassicUiShades"/>, else shade <see cref="TribeColourDefinition.UiShade"/>.</summary>
        public bool TryUi(TribeId tribe, out uint rgb) => TryPlace(tribe, ClassicUiShades, TribeColourDefinition.UiShade, out rgb);
    }
}
