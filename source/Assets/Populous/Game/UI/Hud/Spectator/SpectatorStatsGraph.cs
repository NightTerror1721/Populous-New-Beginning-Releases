using System;
using Populous.Core.Identity;
using Populous.Spectator;
using Populous.UI.Slots.Views;
using UnityEngine;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// Draws the people of every tribe over the match (plan F19.7 P14) into a rectangle of a <see cref="SlotPageGraphic"/>:
    /// one line per tribe in its UI colour (one column per pixel, the samples spread over the width), optional highlight
    /// marks along the bottom. Shared by the Tab screen and the end summary.
    /// </summary>
    internal static class SpectatorStatsGraph
    {
        private static readonly Color32 Well = new Color32(24, 14, 4, 220);
        private static readonly Color32 Grid = new Color32(70, 50, 30, 255);
        private static readonly Color32 Mark = new Color32(255, 227, 154, 255);

        /// <summary>The highest people count drawn (the top of the graph), at least 10.</summary>
        public static int Top(MatchStats stats, ReadOnlySpan<TribeId> tribes)
        {
            int top = 10;
            for (int s = 0; stats != null && s < stats.Count; s++)
            {
                for (int t = 0; t < tribes.Length; t++)
                {
                    top = Math.Max(top, stats.At(s, tribes[t]).People);
                }
            }

            return top;
        }

        // The `columns` columns before `end`, all at height `y`.
        private static void Flat(SlotPageGraphic graphic, int end, int columns, int y, Color32 ink) =>
            graphic.AddFill(new RectInt(end - columns, y, columns, 2), ink);

        /// <summary>Draws the graph of <paramref name="tribes"/> into <paramref name="area"/>; marks at <paramref name="marks"/> ticks.</summary>
        public static void Draw(SlotPageGraphic graphic, RectInt area, MatchStats stats, ReadOnlySpan<TribeId> tribes, Func<TribeId, Color32> colour,
            ReadOnlySpan<long> marks)
        {
            graphic.AddFill(area, Well);
            graphic.AddFill(new RectInt(area.x, area.y + (area.height / 2), area.width, 1), Grid);
            if (stats == null || stats.Count == 0 || area.width <= 0)
            {
                return;
            }

            int top = Top(stats, tribes);
            long first = stats.TickAt(0);
            long span = Math.Max(1, stats.TickAt(stats.Count - 1) - first);
            for (int t = 0; t < tribes.Length; t++)
            {
                Color32 ink = colour(tribes[t]);
                int lastY = int.MinValue;
                int flat = 0; // columns in a row at the same height: one fill
                for (int x = 0; x < area.width; x++)
                {
                    int sample = stats.Count == 1 ? 0 : (int)((long)x * (stats.Count - 1) / Math.Max(1, area.width - 1));
                    int people = stats.At(sample, tribes[t]).People;
                    int y = area.yMax - 2 - (int)((long)people * (area.height - 3) / top);
                    if (y == lastY)
                    {
                        flat++;
                        continue;
                    }

                    Flat(graphic, area.x + x, flat, lastY, ink);
                    flat = 0;
                    int from = lastY == int.MinValue ? y : Math.Min(y, lastY);
                    int to = lastY == int.MinValue ? y : Math.Max(y, lastY);
                    graphic.AddFill(new RectInt(area.x + x, from, 1, to - from + 2), ink);
                    lastY = y;
                }

                Flat(graphic, area.xMax, flat, lastY, ink);
            }

            for (int m = 0; m < marks.Length; m++)
            {
                int x = (int)((marks[m] - first) * (area.width - 1) / span);
                if (x >= 0 && x < area.width)
                {
                    graphic.AddFill(new RectInt(area.x + x, area.yMax - 4, 1, 4), Mark);
                }
            }
        }
    }
}
