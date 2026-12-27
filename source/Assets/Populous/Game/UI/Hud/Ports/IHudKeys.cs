namespace Populous.UI.Hud.Ports
{
    /// <summary>
    /// The keys the HUD reads, as the Input layer's control map gives them this frame (the HUD never reads devices).
    /// </summary>
    public interface IHudKeys
    {
        /// <summary>True on the frame the "next panel page" action (unbound by default) was pressed.</summary>
        bool NextPanelPagePressed { get; }

        /// <summary>
        /// The panel page whose key was pressed this frame (the original: Home spells, Insert buildings, Page Up people), as
        /// the page ids of <c>hud.json</c>; null when none.
        /// </summary>
        string PanelPagePressed { get; }

        /// <summary>True while Ctrl is held.</summary>
        bool Ctrl { get; }

        /// <summary>True while Shift is held.</summary>
        bool Shift { get; }
    }
}
