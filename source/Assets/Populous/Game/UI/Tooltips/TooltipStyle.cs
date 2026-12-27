using System;
using Populous.UI.Common;
using Populous.UI.Hud;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Tooltips
{
    /// <summary>The thing tooltip's look (the 1.5's box), screen pixels.</summary>
    public sealed class TooltipStyle
    {
        /// <summary>Font size, pixels.</summary>
        public float FontSize = 12f;

        /// <summary>Text inset from the box's sides and top.</summary>
        public Vector2 Padding = new Vector2(6f, 4f);

        /// <summary>The box below the pointer.</summary>
        public float BelowPointer = 12f;

        /// <summary>Widest line.</summary>
        public float MaxWidth = 360f;

        /// <summary>Fill (the 1.5's orange).</summary>
        public Color32 Fill = new Color32(226, 140, 26, 235);

        /// <summary>Text.</summary>
        public Color32 Ink = new Color32(255, 240, 180, 255);

        /// <summary>Light left and top edge.</summary>
        public Color32 Light = new Color32(247, 215, 123, 0x80);

        /// <summary>Dark right and bottom edge.</summary>
        public Color32 Dark = new Color32(135, 75, 39, 0x80);

        /// <summary>
        /// The panel tooltip's frame (hfx 591–598) tint: half see-through like the world tooltip's edges, so both boxes read
        /// alike (the opaque frame made the panel's look heavier).
        /// </summary>
        public Color32 Frame = new Color32(255, 255, 255, 0x80);

        /// <summary>
        /// The panel tooltip draws the original's frame (hfx 591–598); off (default) it has the world tooltip's thin light/dark
        /// edges, which Krampus prefers (2026-12-13: the frame looked harsh next to the world's).
        /// </summary>
        public bool PanelFrame;
    }
}
