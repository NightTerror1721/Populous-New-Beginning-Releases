using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>
    /// The side panel's layout (<c>Content/Ui/hud.json</c>, format <c>populous.ui.hud</c>; plan F13.3): panel size and pager
    /// strip, fixed blocks, tabs and the pages they open. Virtual pixels of the 640 × 480 screen, y down.
    /// </summary>
    public sealed class HudLayout
    {
        /// <summary>Creates a layout.</summary>
        public HudLayout(int panelWidth, int pagerWidth, int tabY, int tabWidth, int tabHeight, string startPage,
            IReadOnlyList<HudBlockLayout> blocks, IReadOnlyList<HudPageLayout> pages)
        {
            PanelWidth = panelWidth;
            PagerWidth = pagerWidth;
            TabY = tabY;
            TabWidth = tabWidth;
            TabHeight = tabHeight;
            StartPage = startPage;
            Blocks = blocks;
            Pages = pages;
        }

        /// <summary>Panel width without the pager strip.</summary>
        public int PanelWidth { get; }

        /// <summary>Width of the pager strip, added while a page needs it (Q5).</summary>
        public int PagerWidth { get; }

        /// <summary>Top of the tab row.</summary>
        public int TabY { get; }

        /// <summary>Tab width.</summary>
        public int TabWidth { get; }

        /// <summary>Tab height.</summary>
        public int TabHeight { get; }

        /// <summary>The page shown first.</summary>
        public string StartPage { get; }

        /// <summary>Fixed blocks.</summary>
        public IReadOnlyList<HudBlockLayout> Blocks { get; }

        /// <summary>Pages, in tab order.</summary>
        public IReadOnlyList<HudPageLayout> Pages { get; }

        /// <summary>The page <paramref name="id"/>, or null.</summary>
        public HudPageLayout Page(string id)
        {
            for (int i = 0; i < Pages.Count; i++)
            {
                if (Pages[i].Id == id)
                {
                    return Pages[i];
                }
            }

            return null;
        }
    }
}
