using Populous.Core.Inspection;
using UnityEngine;

namespace Populous.UI.Inspection
{
    /// <summary>Colours and sizes of the inspector panel (dark, as in the approved mockup). Reference units of a 1080p canvas.</summary>
    public static class InspectorLook
    {
        /// <summary>Panel width.</summary>
        public const float Width = 520f;

        /// <summary>Inner padding.</summary>
        public const float Pad = 10f;

        /// <summary>Gap between pills and tiles.</summary>
        public const float Gap = 5f;

        /// <summary>Normal text size.</summary>
        public const float Text = 13f;

        /// <summary>Small text size.</summary>
        public const float Small = 11f;

        /// <summary>A metric's value.</summary>
        public const float Big = 20f;

        /// <summary>Panel background.</summary>
        public static readonly Color Panel = Rgb(0x11151c, 0.94f);

        /// <summary>A card's background.</summary>
        public static readonly Color Card = Rgb(0x1a2029);

        /// <summary>A card's title strip and the parameter groups.</summary>
        public static readonly Color CardHead = Rgb(0x222a35);

        /// <summary>A pill.</summary>
        public static readonly Color Pill = Rgb(0x262e3a);

        /// <summary>A chosen pill or the chosen row.</summary>
        public static readonly Color PillOn = Rgb(0x2f5d9a);

        /// <summary>Main text.</summary>
        public static readonly Color Ink = Rgb(0xe6e9ef);

        /// <summary>Secondary text.</summary>
        public static readonly Color Muted = Rgb(0x8b95a5);

        /// <summary>Accent (a changed parameter, a charging spell).</summary>
        public static readonly Color Accent = Rgb(0x5aa9ff);

        /// <summary>Good.</summary>
        public static readonly Color Good = Rgb(0x4cc38a);

        /// <summary>Warning.</summary>
        public static readonly Color Warning = Rgb(0xf0b429);

        /// <summary>Bad.</summary>
        public static readonly Color Bad = Rgb(0xef5350);

        /// <summary>A meter's empty track.</summary>
        public static readonly Color Track = Rgb(0x2a313c);

        /// <summary>The colour of <paramref name="tone"/> (<paramref name="neutral"/> for the neutral tone).</summary>
        public static Color Of(InspectionTone tone, Color neutral)
        {
            switch (tone)
            {
                case InspectionTone.Good: return Good;
                case InspectionTone.Warning: return Warning;
                case InspectionTone.Bad: return Bad;
                case InspectionTone.Accent: return Accent;
                default: return neutral;
            }
        }

        private static Color Rgb(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, alpha);
    }
}
