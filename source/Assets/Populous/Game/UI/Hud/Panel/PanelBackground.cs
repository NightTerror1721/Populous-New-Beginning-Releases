using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using UnityEngine;

namespace Populous.UI.Hud.Panel
{
    /// <summary>
    /// The side panel's background as one baked surface (plan F13 D20 (1)): the tile over the whole column, the header block,
    /// the totals block drawn over its lower part, the charge-rate well, then the page tile (hfx 712 from the page's origin)
    /// under the hollow page frame, at the panel's width and the screen's height in virtual pixels (the page frame reaches the
    /// bottom when the screen has more than 480 virtual lines). Interactive parts (map, tabs, slots) are drawn over it by their
    /// own views. Pure.
    /// </summary>
    public static class PanelBackground
    {
        /// <summary>Recipe id (cache key).</summary>
        public const string Id = "panel-background";

        /// <summary>Top of the header block (shaman, query, toggle, tribe icons; y 114 less its frame).</summary>
        public const int HeaderTop = 110;

        /// <summary>Height of the header block (the original widget 21: 0, 110, 100 × 64; the totals block covers its lower
        /// part).</summary>
        public const int HeaderHeight = 64;

        /// <summary>Top of the totals block (widget 22: 0, 149, 100 × 64; the page covers its lower part).</summary>
        public const int TotalsTop = 149;

        /// <summary>Height of the totals block.</summary>
        public const int TotalsHeight = 64;

        /// <summary>The charge-rate bar's well (widget 20: 4, 190, 92 × 13 on a 100 px panel).</summary>
        public const int WellLeft = 4;

        /// <summary>Top of the well.</summary>
        public const int WellTop = 190;

        /// <summary>Height of the well.</summary>
        public const int WellHeight = 13;

        /// <summary>Top of the page area (windows 2–4: 0, 204).</summary>
        public const int PageTop = 204;

        /// <summary>The Classic right edge's colour (a 2 px dark strip).</summary>
        public static readonly Color32 EdgeColour = new Color32(0x5a, 0x35, 0x10, 0xff);

        /// <summary>Writes the background of a panel <paramref name="width"/> × <paramref name="height"/> into <paramref name="recipe"/>.</summary>
        public static SurfaceRecipe Build(SurfaceRecipe recipe, int width, int height)
        {
            recipe.Reset(width, height)
                .Tile(HudPieces.PanelTile, 0, 0, width, height)
                .Nine(HudPieces.PanelBlock, 0, HeaderTop, width, HeaderHeight)
                .Nine(HudPieces.PanelBlock, 0, TotalsTop, width, TotalsHeight)
                .Nine(HudPieces.BarWell, WellLeft, WellTop, width - (2 * WellLeft), WellHeight)
                .Tile(HudPieces.PageTile, 0, PageTop, width, Mathf.Max(0, height - PageTop))
                .Nine(HudPieces.PageFrame, 0, PageTop, width, Mathf.Max(0, height - PageTop))
                .Fill(EdgeColour, width - 2, 0, 2, height);
            return recipe;
        }
    }
}
