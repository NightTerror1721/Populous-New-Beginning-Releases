using System;
using System.Collections.Generic;
using Populous.Presentation.Selection;
using UnityEngine;

namespace Populous.App.Original
{
    /// <summary>The selection's look with the pointer, order icons and marks of a pack.</summary>
    internal static class PackSelection
    {
        private const string Folder = "Art/Interface/";
        private const string CursorFolder = Folder + "Cursor/";

        /// <summary>The frames of each order's icon, by the name the converter gives them.</summary>
        private static readonly IReadOnlyDictionary<CursorOrderIcon, string> Strips = new Dictionary<CursorOrderIcon, string>
        {
            [CursorOrderIcon.Move] = "order-walk",
            [CursorOrderIcon.GatherTree] = "order-gather-tree",
            [CursorOrderIcon.GatherPile] = "order-gather-pile",
            [CursorOrderIcon.Enter] = "order-enter",
            [CursorOrderIcon.Build] = "order-build",
            [CursorOrderIcon.Dismantle] = "order-dismantle",
            [CursorOrderIcon.Worship] = "order-worship",
            [CursorOrderIcon.Attack] = "order-attack",
            [CursorOrderIcon.BoardBoat] = "order-board-boat",
            [CursorOrderIcon.BoardBalloon] = "order-board-balloon",
            [CursorOrderIcon.Guard] = "order-guard",
        };

        /// <summary>A copy of <paramref name="shipped"/> (the defaults when null) with every picture taken from <paramref name="textures"/>.</summary>
        public static SelectionStyle Fill(SelectionStyle shipped, PackTextures textures)
        {
            SelectionStyle style = shipped != null ? UnityEngine.Object.Instantiate(shipped) : SelectionStyle.CreateDefault();
            style.name = "Selection style (pack)";
            style.hideFlags = HideFlags.DontSave;
            style.SelectedTexture = textures.Get(Folder + "selected-star.png");
            style.DestinationFrames = Strip(textures, Folder + "destination-sparkle", 0);
            style.CursorArrow = textures.Get(CursorFolder + "pointer-arrow.png");
            style.CursorDigits = Strip(textures, CursorFolder + "count-digit", 0);
            style.CursorMoveIcon = Strip(textures, CursorFolder + Strips[CursorOrderIcon.Move], 0);
            style.CursorQueueArrows = Strip(textures, CursorFolder + "pointer-queue", 2); // numbered 2 … 8
            style.CursorInvalid = textures.Get(CursorFolder + "order-invalid.png");
            foreach (CursorOrderStyle row in style.CursorOrders ?? Array.Empty<CursorOrderStyle>())
            {
                row.Frames = Strips.TryGetValue(row.Icon, out string strip) ? Strip(textures, CursorFolder + strip, 0) : null;
            }

            return style;
        }

        private static Texture2D[] Strip(PackTextures textures, string name, int first)
        {
            var frames = new List<Texture2D>();
            for (Texture2D frame = Frame(first); frame != null; frame = Frame(first + frames.Count))
            {
                frames.Add(frame);
            }

            return frames.ToArray();

            Texture2D Frame(int number) => textures.Get(name + "-" + number.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".png");
        }
    }
}
