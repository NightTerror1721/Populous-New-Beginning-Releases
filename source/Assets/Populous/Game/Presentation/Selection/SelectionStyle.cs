using UnityEngine;

namespace Populous.Presentation.Selection
{
    /// <summary>
    /// How selection feedback looks (plan F6, D15): data, not code, so a mod or the options can change it. The defaults are the
    /// original's as observed in the 1.5 and checked in the 1998 game: the hover brackets (F6.3), the box floor and the beam
    /// (F6.4), the selected mark, the group numbers, the destination sparkle and the selected count by the pointer (F6.7). The
    /// scene's asset is <c>Content/Presentation/SelectionStyle.asset</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Populous/Selection Style")]
    public sealed class SelectionStyle : ScriptableObject
    {
        /// <summary>The screen height the pixel sizes below are given for (the original's 640 × 480 view).</summary>
        public const float ReferenceLines = 480f;

        [Tooltip("Colour of the hover brackets when they do not take the owner's colour.")]
        public Color HoverColour = Color.white;

        [Tooltip("The 1.5 draws the hover brackets in the person's tribe colour (seen in a capture); the 1998 game pulses white.")]
        public bool HoverInOwnerColour = true;

        [Tooltip("Length of each arm of a corner bracket, pixels at 480 lines (the original: 6).")]
        public float HoverArmPixels = 6f;

        [Tooltip("Thickness of the brackets, pixels at 480 lines (the original: 2).")]
        public float HoverThicknessPixels = 2f;

        [Tooltip("Ticks (30 a second) the brackets of a person just clicked flash (the original: 5).")]
        public int ClickFlashTicks = 5;

        [Tooltip("Thickness of the flashing brackets on even clock ticks, pixels at 480 lines (the 1.5: 4, in the hover colour).")]
        public float ClickFlashThicknessPixels = 4f;

        [Tooltip("The box's translucent floor on the terrain.")]
        public Color BoxColour = new Color(1f, 1f, 1f, 0.35f);

        [Tooltip("Draw the map's cell edges inside a box longer than two cells on both sides (the 1998 software renderer; the 1.5 does not, so off by default).")]
        public bool ShowBoxCellLines;

        [Tooltip("Colour of those cell edges.")]
        public Color BoxLineColour = new Color(1f, 1f, 1f, 0.6f);

        [Tooltip("The beam of light from the sky onto the box (research §4.1).")]
        public bool ShowBeam = true;

        [Tooltip("Colour of the beam; its alpha is the strongest, at the ground.")]
        public Color BeamColour = new Color(1f, 1f, 1f, 0.25f);

        [Tooltip("What a selected own follower shows: the original draws a small star above the head (HUD sprite 53).")]
        public SelectedMarkKind SelectedMark = SelectedMarkKind.Star;

        [Tooltip("The star sprite (the original's HUD sprite 53); without it a drawn star in the colour below stands in.")]
        public Texture2D SelectedTexture;

        [Tooltip("Colour of the drawn star (used only without the sprite) and of the brackets mark.")]
        public Color SelectedColour = new Color(1f, 0.86f, 0.2f, 1f);

        [Tooltip("Size of the star, pixels at 480 lines.")]
        public float SelectedMarkPixels = 7f;

        [Tooltip("Gap between the top of the sprite and the mark, pixels at 480 lines.")]
        public float MarkGapPixels = 1f;

        [Tooltip("Show the group numbers over the members when a group key is pressed (D19; the original does, in 1998 too).")]
        public bool ShowGroupNumbers = true;

        [Tooltip("Shadow drawn under each digit (the digit itself takes the tribe's colour).")]
        public Color GroupNumberShadow = new Color(0f, 0f, 0f, 0.8f);

        [Tooltip("How long the numbers stay after the key is released (they show while it is held; the original: 6 frames).")]
        public float GroupNumberSeconds = 0.2f;

        [Tooltip("Size of a font pixel of the digits, pixels at 480 lines (a digit is 3 × 5 of them).")]
        public float DigitPixel = 1f;

        [Tooltip("The sparkle where a move order goes (the original's small sparkle effect); without frames a drawn one stands in.")]
        public Texture2D[] DestinationFrames;

        [Tooltip("Colour of the drawn sparkle (and the tint of the frames).")]
        public Color DestinationColour = Color.white;

        [Tooltip("How long the sparkle lasts, seconds of game time (3 game turns; the 1.5: 4, effect 0x3d).")]
        public float DestinationSeconds = 3f / 12f;

        [Tooltip("Size of the sparkle at its largest (the square a frame fills), pixels at 480 lines.")]
        public float DestinationPixels = 6f;

        [Tooltip("Show how many followers are selected next to the pointer while there is a selection.")]
        public bool ShowSelectedCount = true;

        [Tooltip("Colour of the selected count.")]
        public Color CountColour = Color.white;

        [Tooltip("Ring the building (and scenery) under the pointer with an outline, as the 1.5 does.")]
        public bool ShowOutline = true;

        [Tooltip("Outline scenery (trees, stones…) as well as buildings.")]
        public bool OutlineScenery = true;

        [Tooltip("Outline of the player's own, of neutral and of allied models (the 1.5: white, an ally's red).")]
        public Color OutlineOwnColour = Color.white;

        [Tooltip("Outline of an enemy tribe's models (the 1.5: red).")]
        public Color OutlineEnemyColour = new Color(1f, 0f, 0f, 1f);

        [Tooltip("Rings of the outline outside the silhouette (the 1.5: 4, each 3 intensities dimmer than the one inside it).")]
        public int OutlineRings = 4;

        [Tooltip("Screen pixels of each ring (the 1.5 draws at the screen's resolution: 1).")]
        public float OutlineRingPixels = 1f;

        [Tooltip("Pulse the brackets and the outline (the 1.5: intensity 15 → 9 → 15 every 0.4 s).")]
        public bool Pulse = true;

        [Tooltip("Draw the game's pointer (the arrow, the order icon and the selected count) instead of the system's.")]
        public bool GameCursor = true;

        [Tooltip("The pointer arrow (POINT0-0 sprite 14); its top-left pixel is the hot spot.")]
        public Texture2D CursorArrow;

        [Tooltip("The digits 0 … 9 of the selected count (golden).")]
        public Texture2D[] CursorDigits;

        [Tooltip("Frames of the move order's icon shown right of the count (POINT0-0 sprites 80-83).")]
        public Texture2D[] CursorMoveIcon;

        [Tooltip("The order icons by order (research §10): move, gather wood on a tree, on a pile… Move falls back to CursorMoveIcon.")]
        public CursorOrderStyle[] CursorOrders;

        [Tooltip("The arrows numbered 2 … 8 shown while orders are chained (POINT0-0 sprites 15-21).")]
        public Texture2D[] CursorQueueArrows;

        [Tooltip("The \"no\" sign over an order icon whose target is invalid (hfx0-0 sprite 589).")]
        public Texture2D CursorInvalid;

        [Tooltip("Empty rows at the top of the order icon's cell: the icon is raised by them so its art sits level with the count.")]
        public float CursorIconTopRows = 9f;

        [Tooltip("Frames a second of the order icon (the 1.5: 12).")]
        public float CursorIconFps = 12f;

        [Tooltip("The count starts this far right of the hot spot, pixels at 480 lines (the 1.5: 15).")]
        public float CursorCountOffsetPixels = 15f;

        [Tooltip("Gap between the count and the order icon, pixels at 480 lines (closer than the original's 12).")]
        public float CursorIconGapPixels = 4f;

        [Tooltip("Size of the count's digits relative to the other cursor sprites (a little larger).")]
        public float CursorCountScale = 1.5f;

        [Tooltip("Frames a second of the destination sparkle's sprites (the 1.5: one a game turn, 12).")]
        public float DestinationFps = 12f;

        /// <summary>A style with the defaults, for scenes that have no asset (the caller destroys it).</summary>
        public static SelectionStyle CreateDefault()
        {
            var style = CreateInstance<SelectionStyle>();
            style.name = "Selection style (defaults)";
            style.hideFlags = HideFlags.DontSave;
            return style;
        }

        /// <summary>Pixels on a screen of <paramref name="screenHeight"/> lines for a size given at 480 lines (never under 1).</summary>
        public static float Scaled(float pixelsAt480, float screenHeight) =>
            Mathf.Max(1f, Mathf.Round(pixelsAt480 * Mathf.Max(screenHeight, 1f) / ReferenceLines));
    }
}
