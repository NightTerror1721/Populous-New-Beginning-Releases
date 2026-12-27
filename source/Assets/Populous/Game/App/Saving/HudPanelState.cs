namespace Populous.App.Saving
{
    /// <summary>What the HUD part of a save keeps (plan F17.3 §3.4 H): the side panel's page and each page's strip.</summary>
    public struct HudPanelState
    {
        /// <summary>The page shown (spells, buildings, people…).</summary>
        public int Page;

        /// <summary>The strip shown on each page (▲n/m▼), by page.</summary>
        public int[] Strips;
    }
}
