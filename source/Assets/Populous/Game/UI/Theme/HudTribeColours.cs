using Populous.Core.Identity;
using Populous.Data.Appearance;
using UnityEngine;

namespace Populous.UI.Theme
{
    /// <summary>
    /// The tribes' UI colour (spell and training bars, message bars, names): the match's <see cref="TribePalette"/> when there
    /// is one (plan F19.4.5), else <see cref="Classic"/>, the original's by tribe (in the original: palette 222, 244, 236, 226;
    /// tribes 5–8 the 1.5's).
    /// </summary>
    public static class HudTribeColours
    {
        /// <summary>The classic UI colours of tribes 1–8 (index = tribe − 1).</summary>
        public static readonly Color32[] Classic =
        {
            new Color32(0x67, 0x6f, 0xdf, 255), new Color32(0xa3, 0x13, 0x00, 255), new Color32(0xa3, 0x77, 0x13, 255),
            new Color32(0x17, 0x67, 0x3f, 255), new Color32(0x1f, 0x9f, 0xbf, 255), new Color32(0xbf, 0x3f, 0x9f, 255),
            new Color32(0x3f, 0x3f, 0x3f, 255), new Color32(0xdf, 0x7f, 0x1f, 255),
        };

        /// <summary>The UI colour of <paramref name="tribe"/> (1–8; neutral: the first).</summary>
        public static Color32 Ui(TribePalette palette, TribeId tribe)
        {
            if (palette != null && palette.TryUi(tribe, out uint rgb))
            {
                return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            }

            return Classic[tribe.IsNeutral ? 0 : (tribe.Raw - 1) % Classic.Length];
        }

        /// <summary>A new table of the UI colours of tribes 1–8 (index = tribe − 1).</summary>
        public static Color32[] Table(TribePalette palette)
        {
            var table = new Color32[TribeId.MaxTribes];
            for (int i = 0; i < table.Length; i++)
            {
                table[i] = Ui(palette, TribeId.FromIndex(i));
            }

            return table;
        }
    }
}
