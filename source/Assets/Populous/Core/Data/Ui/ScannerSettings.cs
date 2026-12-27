using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>
    /// The scanner's look and rules (<c>Content/Ui/scanner.json</c>, format <c>populous.ui.scanner</c>). Sizes are pixels of
    /// the square scanner texture (the whole map) unless named virtual.
    /// </summary>
    public sealed class ScannerSettings
    {
        /// <summary>Tribe colour slots per tribe (circle, person, building).</summary>
        public const int TribeSlots = 3;

        private readonly ScannerDotStyle[] _dots;
        private readonly byte[] _tribes;

        /// <summary>Settings.</summary>
        public ScannerSettings(int textureSide, int zoomPermille, int maskRadius, int circlePlus, int arrowTip, int arrowSpread, int blinkMask,
            bool showHiddenPeople, bool showHiddenBuildings, IReadOnlyList<ScannerDotStyle> dots, string fightSprite, int fightPermille,
            ScannerColour circleColour, ScannerColour arrowColour, IReadOnlyList<byte> tribeColours)
        {
            TextureSide = textureSide;
            ZoomPermille = zoomPermille;
            MaskRadius = maskRadius;
            CirclePlus = circlePlus;
            ArrowTip = arrowTip;
            ArrowSpread = arrowSpread;
            BlinkMask = blinkMask;
            ShowHiddenPeople = showHiddenPeople;
            ShowHiddenBuildings = showHiddenBuildings;
            FightSprite = fightSprite;
            FightPermille = fightPermille;
            CircleColour = circleColour;
            ArrowColour = arrowColour;
            _dots = new ScannerDotStyle[dots?.Count ?? 0];
            for (int i = 0; i < _dots.Length; i++)
            {
                _dots[i] = dots[i];
            }

            _tribes = new byte[tribeColours?.Count ?? 0];
            for (int i = 0; i < _tribes.Length; i++)
            {
                _tribes[i] = tribeColours[i];
            }
        }

        /// <summary>Side of the scanner texture (power of two): the whole map, resampled.</summary>
        public int TextureSide { get; }

        /// <summary>The map quad's side over the widget's width, ‰ (the original 1.2).</summary>
        public int ZoomPermille { get; }

        /// <summary>Radius of the round view, virtual pixels.</summary>
        public int MaskRadius { get; }

        /// <summary>The player circle's radius is widget width / 16 + this.</summary>
        public int CirclePlus { get; }

        /// <summary>The north arrow's tip is this far beyond the circle, virtual pixels.</summary>
        public int ArrowTip { get; }

        /// <summary>Half the arrow's base, angle steps of 2048 (0x50).</summary>
        public int ArrowSpread { get; }

        /// <summary>Fights show while <c>turn &amp; BlinkMask</c> is set (4).</summary>
        public int BlinkMask { get; }

        /// <summary>Other tribes' people shown outside the watched cells (the original's option bit, off).</summary>
        public bool ShowHiddenPeople { get; }

        /// <summary>Other tribes' buildings shown outside the watched cells (off).</summary>
        public bool ShowHiddenBuildings { get; }

        /// <summary>Dot styles.</summary>
        public IReadOnlyList<ScannerDotStyle> Dots => _dots;

        /// <summary>The HUD sprite of a fight (hfx 59, crossed swords).</summary>
        public string FightSprite { get; }

        /// <summary>The fight sprite's size over its pixels, ‰.</summary>
        public int FightPermille { get; }

        /// <summary>The player circle's colour.</summary>
        public ScannerColour CircleColour { get; }

        /// <summary>The north arrow's colour.</summary>
        public ScannerColour ArrowColour { get; }

        /// <summary>Tribe count with colours.</summary>
        public int TribeCount => _tribes.Length / TribeSlots;

        /// <summary>The style of <paramref name="kind"/>, or null.</summary>
        public ScannerDotStyle Dot(ScannerDotKind kind)
        {
            foreach (ScannerDotStyle d in _dots)
            {
                if (d.Kind == kind)
                {
                    return d;
                }
            }

            return null;
        }

        /// <summary>Palette index of colour <paramref name="slot"/> of tribe index <paramref name="tribe"/>.</summary>
        public int TribeColour(int tribe, int slot) => _tribes[(tribe * TribeSlots) + slot];
    }
}
