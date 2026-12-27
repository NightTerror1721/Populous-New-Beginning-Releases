using System;
using System.Collections.Generic;
using System.Text;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>
    /// Draws a scroll bar (D21; the original has none) from the original's own pieces: the slider's sunken track
    /// (<c>feslider</c> front end, <c>igmslidr</c> in game) and the raised 4 px bevel of <c>feboxes</c> 19–27 as the thumb.
    /// </summary>
    public static class ScrollBarLook
    {
        /// <summary>Bar thickness, virtual px.</summary>
        public const float Thickness = 10f;

        /// <summary>The raised bevel (thumbs, separators).</summary>
        public const string Bevel = "fe-bevel";

        /// <summary>Adds the bar of <paramref name="scroll"/> over <paramref name="rect"/>.</summary>
        public static void Draw(MenuGraphic g, Rect rect, ScrollBar scroll, bool vertical, bool focused, bool inGame = false)
        {
            g.Nine(inGame ? "igm-slider-track" : "slider-track", rect, new Color32(255, 255, 255, 255));
            float track = vertical ? rect.height : rect.width;
            float start = scroll.ThumbStart(track), length = scroll.ThumbLength(track);
            Rect thumb = vertical ? new Rect(rect.x + 1f, rect.y + start, rect.width - 2f, length) : new Rect(rect.x + start, rect.y + 1f, length, rect.height - 2f);
            g.Nine(Bevel, thumb, focused ? new Color32(255, 255, 255, 255) : new Color32(0xd8, 0xc8, 0xb0, 255));
        }

        /// <summary>
        /// A press at <paramref name="at"/> (track units from its start) on a bar of <paramref name="track"/>: true and the grab
        /// offset when on the thumb (drag), else one page towards it.
        /// </summary>
        public static bool Press(ScrollBar scroll, float at, float track, out float grab)
        {
            float start = scroll.ThumbStart(track);
            grab = at - start;
            if (at >= start && at <= start + scroll.ThumbLength(track))
            {
                return true;
            }

            scroll.ClickTrack(at, track);
            return false;
        }
    }
}
