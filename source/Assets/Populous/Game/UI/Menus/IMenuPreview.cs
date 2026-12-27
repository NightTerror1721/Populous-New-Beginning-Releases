using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A picture a <c>mapPreview</c> widget shows (plan F19.5.5): a texture and markers on it (a map's start sites), each with
    /// a colour and a short text; a press on a marker goes back to the source.
    /// </summary>
    public interface IMenuPreview
    {
        /// <summary>The picture, or null while there is none.</summary>
        Texture Texture { get; }

        /// <summary>Grows when the picture or the markers change.</summary>
        int Version { get; }

        /// <summary>Marker count.</summary>
        int MarkerCount { get; }

        /// <summary>Marker <paramref name="i"/>'s place, 0 … 1 across the picture, y down.</summary>
        Vector2 MarkerAt(int i);

        /// <summary>Marker <paramref name="i"/>'s colour.</summary>
        Color32 MarkerColour(int i);

        /// <summary>Marker <paramref name="i"/>'s text (a seat number), or null.</summary>
        string MarkerText(int i);

        /// <summary>A press on marker <paramref name="i"/>.</summary>
        void Press(int i);

        /// <summary>The map's objects shown as dots (trees, stone heads, worship sites, wild people), under the markers.</summary>
        int DotCount { get; }

        /// <summary>Dot <paramref name="i"/>'s place, 0..1 across the picture (x right, y down).</summary>
        Vector2 DotAt(int i);

        /// <summary>Dot <paramref name="i"/>'s colour.</summary>
        Color32 DotColour(int i);

        /// <summary>Dot <paramref name="i"/>'s side, px of the 256-px picture (the view scales it).</summary>
        float DotSize(int i);

        /// <summary>Real-time step (a picture made late, after the edits settle).</summary>
        void Tick(float seconds);
    }
}
