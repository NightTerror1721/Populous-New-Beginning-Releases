using UnityEngine;

namespace Populous.UI.Hud.Panel
{
    /// <summary>
    /// The side panel's fixed parts in virtual pixels from the panel's top-left (the original window 1). The blocks and pages
    /// that vary are in <c>hud.json</c>; these are the original's widgets inside them.
    /// </summary>
    public static class SidePanelLayout
    {
        /// <summary>Shaman portrait (widget 1).</summary>
        public static readonly RectInt Shaman = new RectInt(33, 114, 30, 35);

        /// <summary>Shaman health bar (widget 2).</summary>
        public static readonly RectInt Health = new RectInt(64, 126, 10, 22);

        /// <summary>Query button (widget 19), disabled until the encyclopaedia (Q9).</summary>
        public static readonly RectInt Query = new RectInt(64, 114, 13, 12);

        /// <summary>Commandee toggle (widget 12): counts and selection on screen vs whole world.</summary>
        public static readonly RectInt Toggle = new RectInt(6, 122, 24, 18);

        /// <summary>First enemy tribe icon (widgets 6–11); the next ones go down by <see cref="TribeIconPitch"/>.</summary>
        public static readonly RectInt TribeIcon = new RectInt(78, 114, 20, 11);

        /// <summary>Vertical pitch of the enemy tribe icons.</summary>
        public const int TribeIconPitch = 12;

        /// <summary>Total followers and housing bar (widget 13).</summary>
        public static readonly RectInt Totals = new RectInt(0, 153, 15, 36);

        /// <summary>First per-type count (widgets 14–18), then one every <see cref="CountPitch"/>.</summary>
        public static readonly RectInt Count = new RectInt(16, 153, 15, 36);

        /// <summary>Horizontal pitch of the per-type counts.</summary>
        public const int CountPitch = 16;

        /// <summary>Spell charge-rate bar (widget 20).</summary>
        public static readonly RectInt ChargeRate = new RectInt(4, 190, 92, 13);

        /// <summary>Tab pitch (tabs at x 0 / 32 / 64).</summary>
        public const int TabPitch = 32;
    }
}
