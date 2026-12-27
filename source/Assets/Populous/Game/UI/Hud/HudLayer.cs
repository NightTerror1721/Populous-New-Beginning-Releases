namespace Populous.UI.Hud
{
    /// <summary>
    /// The HUD's canvases, split by how often they change (plan F13 D20 (4)): a change rebuilds only its own canvas's
    /// batches. Sorted bottom to top in this order.
    /// </summary>
    public enum HudLayer : byte
    {
        /// <summary>Baked backgrounds and frames: rebuilt on resize, theme or page change.</summary>
        Static = 0,

        /// <summary>The scanner's texture (rewritten each frame, no canvas rebuild).</summary>
        Scanner = 1,

        /// <summary>Slot buttons of the pages: rebuilt when a version stamp moves.</summary>
        Slots = 2,

        /// <summary>Bars, counters and anything that follows the pointer: may change every frame.</summary>
        Live = 3,

        /// <summary>The message stack: moves every frame while icons fall.</summary>
        Messages = 4,

        /// <summary>Tooltips, info popups and the message box.</summary>
        Popups = 5,
    }
}
