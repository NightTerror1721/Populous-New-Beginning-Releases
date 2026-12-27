using System;
using Populous.Data.Ui;
using UnityEngine;

namespace Populous.UI.Messages
{
    /// <summary>
    /// The open message box's buttons and size, in virtual pixels.
    /// </summary>
    public static class MessageBoxLayout
    {
        /// <summary>Side of a slab tile.</summary>
        public const int Tile = 16;

        private static readonly MessageBoxButton[] OkOnly = { MessageBoxButton.Ok };
        private static readonly MessageBoxButton[] OkDelete = { MessageBoxButton.Ok, MessageBoxButton.Delete };
        private static readonly MessageBoxButton[] OkSaveExit = { MessageBoxButton.Ok, MessageBoxButton.Save, MessageBoxButton.Exit };

        /// <summary>The original text id of a button's label.</summary>
        public static int TextOf(MessageBoxButton button) => button switch
        {
            MessageBoxButton.Delete => 323,
            MessageBoxButton.Save => 278,
            MessageBoxButton.Exit => 279,
            _ => 227,
        };

        /// <summary>
        /// The buttons for a message with <paramref name="flags"/>: Save / Exit for the end-of-level box (0x100000); Delete for
        /// a deletable one that is not deleted on close anyway (flag 1 without 0x200); else OK alone.
        /// </summary>
        public static MessageBoxButton[] ButtonsFor(MessageFlags flags)
        {
            if ((flags & MessageFlags.SaveExitBox) != 0)
            {
                return OkSaveExit;
            }

            return (flags & MessageFlags.Deletable) != 0 && (flags & MessageFlags.DeleteOnClose) == 0 ? OkDelete : OkOnly;
        }

        /// <summary>
        /// The box in tiles and its parts, from the text block and the buttons' label widths (virtual px), the game font's
        /// <paramref name="charWidth"/> / <paramref name="charHeight"/> ('A'), centred in <paramref name="view"/> (y down).
        /// </summary>
        public static Box Layout(Vector2 text, ReadOnlySpan<float> labels, float charWidth, float charHeight, Rect view)
        {
            float pad = charWidth * 24f / 16f;
            float buttonH = charHeight * 22f / 16f;
            float gap = charWidth * 48f / 16f;
            float buttons = 0f;
            for (int i = 0; i < labels.Length; i++)
            {
                buttons += labels[i] + (2f * charWidth * 32f / 16f);
            }

            buttons += gap * Math.Max(0, labels.Length - 1);
            int cols = Mathf.CeilToInt((Math.Max(text.x, buttons) + (4f * pad)) / Tile);
            int rows = Mathf.CeilToInt(((5f * pad) + text.y + buttonH) / Tile);
            float w = cols * Tile, h = rows * Tile;
            var box = new Rect(view.x + Mathf.Floor((view.width - w) / 2f), view.y + Mathf.Floor(view.height / 32f), w, h);
            var textRect = new Rect(box.x + Mathf.Floor((w - text.x) / 2f), box.y + (charHeight * 22f / 16f), text.x, text.y);
            return new Box { Rect = box, Columns = cols, Rows = rows, Text = textRect, ButtonHeight = buttonH, ButtonTop = box.yMax - (charHeight * 12f / 16f) - buttonH };
        }

        /// <summary>
        /// The button rects of <see cref="Layout"/>'s box: one centred under the text; several spread across the text's width,
        /// the first at its left and the last at its right.
        /// </summary>
        public static void Buttons(in Box box, ReadOnlySpan<float> labels, float charWidth, Span<Rect> rects)
        {
            int n = labels.Length;
            if (n == 0)
            {
                return;
            }

            if (n == 1)
            {
                float w = Width(labels[0], charWidth);
                rects[0] = new Rect(box.Rect.x + Mathf.Floor((box.Rect.width - w) / 2f), box.ButtonTop, w, box.ButtonHeight);
                return;
            }

            float left = Math.Min(box.Text.x, box.Rect.x + (box.Rect.width / 2f) - (TotalWidth(labels, charWidth) / 2f));
            float right = Math.Max(box.Text.xMax, left + TotalWidth(labels, charWidth));
            float sum = 0f;
            for (int i = 0; i < n; i++)
            {
                sum += Width(labels[i], charWidth);
            }

            float space = n > 1 ? (right - left - sum) / (n - 1) : 0f;
            float x = left;
            for (int i = 0; i < n; i++)
            {
                rects[i] = new Rect(Mathf.Floor(x), box.ButtonTop, Width(labels[i], charWidth), box.ButtonHeight);
                x += Width(labels[i], charWidth) + space;
            }
        }

        private static float Width(float label, float charWidth) => label + (2f * charWidth * 32f / 16f);

        private static float TotalWidth(ReadOnlySpan<float> labels, float charWidth)
        {
            float sum = 0f;
            for (int i = 0; i < labels.Length; i++)
            {
                sum += labels[i] + (2f * charWidth * 32f / 16f);
            }

            return sum + (charWidth * 48f / 16f * Math.Max(0, labels.Length - 1));
        }

        /// <summary>A laid-out box (virtual px, y down).</summary>
        public struct Box
        {
            /// <summary>The slab.</summary>
            public Rect Rect;

            /// <summary>Slab tiles across.</summary>
            public int Columns;

            /// <summary>Slab tiles down.</summary>
            public int Rows;

            /// <summary>The text block.</summary>
            public Rect Text;

            /// <summary>Button height.</summary>
            public float ButtonHeight;

            /// <summary>Buttons' top.</summary>
            public float ButtonTop;
        }
    }
}
