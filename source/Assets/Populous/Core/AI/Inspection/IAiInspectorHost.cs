using Populous.Core.Identity;

namespace Populous.AI.Inspection
{
    /// <summary>
    /// What the AI inspector needs from the program around it (the viewer, later the level editor): who is observed, the
    /// map overlay, the clipboard and translated texts (so the parameter search also finds names in the player's language).
    /// </summary>
    public interface IAiInspectorHost
    {
        /// <summary>Makes <paramref name="tribe"/> the observed tribe (the camera and the overlay may follow).</summary>
        void Observe(TribeId tribe);

        /// <summary>True when a map overlay can be drawn.</summary>
        bool HasOverlay { get; }

        /// <summary>Overlay mode: 0 off, 1 influence, 2 tasks, 3 plan.</summary>
        int OverlayMode { get; set; }

        /// <summary>Influence layer: −1 control, 0 own … 5 enemy value.</summary>
        int OverlayLayer { get; set; }

        /// <summary>Puts <paramref name="text"/> on the clipboard.</summary>
        void Copy(string text);

        /// <summary>The text of <paramref name="key"/> in the player's language (the key itself when unknown).</summary>
        string Translate(string key);
    }
}
