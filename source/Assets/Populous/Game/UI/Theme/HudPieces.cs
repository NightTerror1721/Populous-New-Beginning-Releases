namespace Populous.UI.Theme
{
    /// <summary>
    /// Our names of the HUD's sprites (plan F13 D8): the importer writes the original's pieces under these names (a 9-slice
    /// <c>x</c> as <c>x-0</c> … <c>x-8</c>: TL, T, TR, L, C, R, BL, B, BR) and the views ask for these names only, never the
    /// original's indices (those live in <c>Populous.Formats.Graphics.HudSprites</c>).
    /// </summary>
    public static class HudPieces
    {
        private static readonly string[] TribeBoxes =
        {
            "tribe-box-0", "tribe-box-1", "tribe-box-2", "tribe-box-3", "tribe-box-4", "tribe-box-5", "tribe-box-6", "tribe-box-7", "tribe-box-8",
        };

        private static readonly string[] TribeBoxesHeld = System.Array.ConvertAll(TribeBoxes, box => box + "-held");

        /// <summary>The side panel's background tile.</summary>
        public const string PanelTile = "panel-tile";

        /// <summary>The panel's block frame, header and totals (9-slice 701–706, 559, 562, 560).</summary>
        public const string PanelBlock = "panel-block";

        /// <summary>The page area's frame (9-slice 707–711, 559, 562, 560, hollow).</summary>
        public const string PageFrame = "page-frame";

        /// <summary>The page area's tile, laid from the page's origin (hfx 712).</summary>
        public const string PageTile = "page-tile";

        /// <summary>The sunken well of bars (charge rate; 9-slice 1014–1021, hollow).</summary>
        public const string BarWell = "bar-well";

        /// <summary>Tab frames: rest, hover, held (740–766).</summary>
        public const string TabFrame = "tab-frame";

        /// <summary>Hovered tab frame.</summary>
        public const string TabFrameHover = "tab-frame-hover";

        /// <summary>Held / selected tab frame.</summary>
        public const string TabFrameHeld = "tab-frame-held";

        /// <summary>The scanner's round frame (690–697, hollow).</summary>
        public const string MapFrame = "map-frame";

        /// <summary>Toggle frame (commandee), rest (767–775).</summary>
        public const string ToggleFrame = "toggle-frame";

        /// <summary>Hovered or held toggle frame while off (776–784).</summary>
        public const string ToggleFrameHover = "toggle-frame-hover";

        /// <summary>Toggle frame while on.</summary>
        public const string ToggleFrameOn = "toggle-frame-on";

        /// <summary>Small frame of the query button, message icons and the message box (1005–1013).</summary>
        public const string SmallFrame = "small-frame";

        /// <summary>Hovered small frame (996–1004).</summary>
        public const string SmallFrameHover = "small-frame-hover";

        /// <summary>Held small frame (1014–1022).</summary>
        public const string SmallFrameHeld = "small-frame-held";

        /// <summary>The shaman box's frame (in the original: 713–721).</summary>
        public const string ShamanFrame = "shaman-frame";

        /// <summary>The shaman box's frame while pressed (in the original: 722–730).</summary>
        public const string ShamanFrameHeld = "shaman-frame-held";

        /// <summary>A tribe's colour box (header widgets 6–11): <c>tribe-frame-&lt;tribe 0–3&gt;</c>, <c>…-hover</c>, <c>…-held</c>.</summary>
        public const string TribeFramePrefix = "tribe-frame-";

        /// <summary>
        /// Tribe <paramref name="raw"/>'s (1–8) colour box in the match's colour: made in the atlas from the classic boxes
        /// (HudAtlas.PaintTribeBoxes, plan F19.4.5); its pieces as <see cref="TribeFramePrefix"/>'s, hover at <c>…-hover</c>.
        /// </summary>
        public static string TribeBox(int raw) => (uint)raw < (uint)TribeBoxes.Length ? TribeBoxes[raw] : "tribe-box-" + raw.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The same box pushed in, an ally's.</summary>
        public static string TribeBoxHeld(int raw) => (uint)raw < (uint)TribeBoxesHeld.Length ? TribeBoxesHeld[raw] : TribeBox(raw) + "-held";

        /// <summary>Button frames of the message box (821–847): normal, hover, pressed.</summary>
        public const string ButtonFrame = "button-frame";

        /// <summary>Hovered button frame.</summary>
        public const string ButtonFrameHover = "button-frame-hover";

        /// <summary>Pressed button frame.</summary>
        public const string ButtonFrameHeld = "button-frame-held";

        /// <summary>Off spell button frames: rest, hover, held (510–536).</summary>
        public const string ButtonFrameOff = "button-frame-off";

        /// <summary>Hovered off spell button frame.</summary>
        public const string ButtonFrameOffHover = "button-frame-off-hover";

        /// <summary>Held off spell button frame.</summary>
        public const string ButtonFrameOffHeld = "button-frame-off-held";

        /// <summary>The "?" of a discoverable spell (1056) and building (1055).</summary>
        public const string Question = "question";

        /// <summary>The "?" of a discoverable building.</summary>
        public const string BuildingQuestion = "building-question";

        /// <summary>One white texel the atlas always has (bars and fills).</summary>
        public const string White = "white";

        /// <summary>Slot frames of the pages (794–820): normal, hover, pressed.</summary>
        public const string SlotFrame = "slot-frame";

        /// <summary>Hovered slot frame.</summary>
        public const string SlotFrameHover = "slot-frame-hover";

        /// <summary>Pressed slot frame.</summary>
        public const string SlotFrameHeld = "slot-frame-held";

        /// <summary>The tooltip's frame (591–598, hollow).</summary>
        public const string TooltipFrame = "tooltip-frame";

        /// <summary>The message box's parchment tile (1462).</summary>
        public const string Parchment = "parchment";

        /// <summary>Shot pips by kind (charge, bonus, empty, empty held, unavailable, unavailable held: 54, 65, 55, 68, 66, 67).</summary>
        public static readonly string[] Pips = { "pip-charge", "pip-bonus", "pip-empty", "pip-empty-pressed", "pip-unavailable", "pip-unavailable-pressed" };
    }
}
