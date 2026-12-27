using System;
using Populous.Simulation.Orders;
using UnityEngine;

namespace Populous.UI.Info
{
    /// <summary>
    /// How info popups look and live: the original's palette colours and the 1.5's alphas, timings and icon names. View data
    /// with the original's values by default, changeable without code.
    /// </summary>
    [Serializable]
    public sealed class ThingInfoStyle
    {
        /// <summary>Screen pixels per popup pixel (the original draws 1:1; Krampus's review asks 25 % bigger).</summary>
        public float Scale = 1.25f;

        /// <summary>Seconds the pointer rests on a thing before its popup opens (≈ one second of frames).</summary>
        public float HoverSeconds = 1f;

        /// <summary>Seconds of the dismantle sign's and the low health bar's blink.</summary>
        public float BlinkSeconds = 0.25f;

        /// <summary>Seconds the house shows pressed after a click.</summary>
        public float PressSeconds = 0.15f;

        /// <summary>Hold of a person or scenery popup, frames (the 1.5).</summary>
        public int HoldFrames = ThingInfoLife.HoldFrames;

        /// <summary>Hold of a building or plan popup, frames (the 1.5).</summary>
        public int BuildingHoldFrames = ThingInfoLife.BuildingHoldFrames;

        /// <summary>Dissolve patterns cycled by new popups (the original's 13).</summary>
        public int DissolvePatterns = 13;

        /// <summary>Module fill: palette 0x9a at the 1.5's 0x80 alpha.</summary>
        public Color32 BoxFill = new Color32(223, 155, 31, 0x80);

        /// <summary>Module light edge (left, top): palette 0x9d.</summary>
        public Color32 BoxLight = new Color32(247, 215, 123, 0x80);

        /// <summary>Module dark edge (right, bottom): palette 0x96.</summary>
        public Color32 BoxDark = new Color32(135, 75, 39, 0x80);

        /// <summary>A filled slot's shadow at (+1, +1): the palette's pick of (12, 12, 12), 0xac.</summary>
        public Color32 Shade = new Color32(11, 15, 11, 0xff);

        /// <summary>An empty slot's or missing log's silhouette: the shadow colour at the 1.5's 0x55 alpha.</summary>
        public Color32 Ghost = new Color32(11, 15, 11, 0x55);

        /// <summary>Tint of a greyed button (the vehicle popup's leave-all button while nobody can get off).</summary>
        public Color32 Greyed = new Color32(128, 128, 128, 0xc0);

        /// <summary>A command icon's silhouette at (+1, +1): palette 0x96.</summary>
        public Color32 IconShadow = new Color32(135, 75, 39, 0xff);

        /// <summary>Birth bar: the palette's pick of pure green, 0xe4 (the 1.5's 0x16043164d).</summary>
        public Color32 Birth = new Color32(47, 171, 99, 0xff);

        /// <summary>Upgrade and worship bars: the palette's pick of pure red, 0x8b.</summary>
        public Color32 Upgrade = new Color32(255, 37, 0, 0xff);

        /// <summary>A person's health bar: the palette's pick of white, 0x82.</summary>
        public Color32 Health = new Color32(255, 255, 255, 0xff);

        /// <summary>
        /// The 1.5's building health bar over 50 % (the colour as Krampus's 1.5 captures show it).
        /// </summary>
        public Color32 BuildingHealth = new Color32(135, 163, 65, 0xff);

        /// <summary>
        /// The training bar's colour per tribe (palette 222, 244, 236, 226, as the spell bar's; tribes 5–8 the 1.5's extra
        /// tribes, not checked); the match's colours replace them (plan F19.4.5).
        /// </summary>
        public Color32[] TribeBars = (Color32[])Populous.UI.Theme.HudTribeColours.Classic.Clone();

        /// <summary>The 1.5's building health bar between 26 % and 50 %.</summary>
        public Color32 HealthHalf = new Color32(0xde, 0x99, 0, 0xff);

        /// <summary>The 1.5's person health number over the box.</summary>
        public Color32 HealthNumber = new Color32(88, 216, 140, 0xff);

        /// <summary>Font size of the person health number, pixels.</summary>
        public int HealthNumberSize = 11;

        /// <summary>Height of the person health number's line over the box, pixels.</summary>
        public int HealthNumberHeight = 18;

        /// <summary>Font size of the tooltip text, pixels.</summary>
        public int TooltipFontSize = 12;

        /// <summary>Tooltip text inset from the box's sides and top, pixels.</summary>
        public Vector2 TooltipPadding = new Vector2(6f, 4f);

        /// <summary>Tooltip box below the pointer, pixels.</summary>
        public float TooltipBelowPointer = 12f;

        /// <summary>Seconds the pointer rests on an own building or person before its tooltip shows.</summary>
        public float TooltipDelaySeconds = 0.4f;

        /// <summary>Widest tooltip line, screen pixels.</summary>
        public float TooltipMaxWidth = 360f;

        /// <summary>Tooltip box fill (the 1.5's orange).</summary>
        public Color32 TooltipFill = new Color32(226, 140, 26, 235);

        /// <summary>Tooltip text and mouse icons.</summary>
        public Color32 TooltipInk = new Color32(255, 240, 180, 255);

        /// <summary>Icon of a person without orders (the original's "zzz", 39).</summary>
        public string IdleIcon = "command-idle";

        /// <summary>Icon of an order kind without an entry in <see cref="OrderIcons"/>.</summary>
        public string UnknownOrderIcon = "command-move";

        /// <summary>
        /// The icon of each order kind (move 25, gather wood 28 or 37 from a pile, drop wood 25, build 30, go in 27, guard and
        /// patrol 36).
        /// </summary>
        public OrderIcon[] OrderIcons =
        {
            new OrderIcon(OrderKind.Move, "command-move"),
            new OrderIcon(OrderKind.GatherWood, "command-gather-tree", "command-gather-pile"),
            new OrderIcon(OrderKind.DropWood, "command-move"),
            new OrderIcon(OrderKind.Build, "command-build"),
            new OrderIcon(OrderKind.EnterBuilding, "command-enter"),
            new OrderIcon(OrderKind.Guard, "command-guard"),
            new OrderIcon(OrderKind.Patrol, "command-guard"),
            new OrderIcon(OrderKind.Worship, "command-pray"),
            new OrderIcon(OrderKind.GuardShaman, "command-guard"),
        };
    }
}
