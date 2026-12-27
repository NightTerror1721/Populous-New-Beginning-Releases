using System;
using Populous.Simulation.Queries;

namespace Populous.UI.Info
{
    /// <summary>
    /// The 1.5's building health bar (6 px) on top, as wide as the content. The content (width W) is centred in the box, W
    /// rounded up to 8; the stalk (sprite 52) under it with its tip on the anchor. Pure: writes into the caller's array.
    /// </summary>
    public static class ThingInfoLayout
    {
        /// <summary>Icon key: a brave (the empty slot's silhouette).</summary>
        public const int BraveSprite = (int)ThingInfoIcon.Brave;

        /// <summary>Icon key: a log.</summary>
        public const int LogSprite = (int)ThingInfoIcon.Log;

        /// <summary>Icon key: dismantling (and its blink frame, +1).</summary>
        public const int DismantleSprite = (int)ThingInfoIcon.Dismantle;

        /// <summary>Icon key: the house (hover +1, pressed +2).</summary>
        public const int HouseSprite = (int)ThingInfoIcon.House;

        /// <summary>Icon key: the stalk under the box.</summary>
        public const int StalkSprite = (int)ThingInfoIcon.Stalk;

        /// <summary>Icon key: the selected person's marker.</summary>
        public const int SelectedSprite = (int)ThingInfoIcon.Selected;

        /// <summary>The empty slot of a site only shamans worship.</summary>
        public const int ShamanSprite = (int)ThingInfoIcon.Shaman;

        /// <summary>Bar colour: birth (green).</summary>
        public const int BirthTint = 0;

        /// <summary>Bar colour: upgrade (red).</summary>
        public const int UpgradeTint = 1;

        /// <summary>Bar colour: health (white).</summary>
        public const int HealthTint = 2;

        /// <summary>Bar colour: worship (red).</summary>
        public const int WorshipTint = 4;

        /// <summary>Command icons the person popup is measured for (the original's 8 order slots).</summary>
        public const int CommandSlots = 8;

        /// <summary>Bar colour: the 1.5's building health (green, orange, red).</summary>
        public const int BuildingHealthTint = 3;

        /// <summary>Rows of the building health bar's value, under its light top edge.</summary>
        public const int BuildingHealthRows = 3;

        /// <summary>Pitch of one slot or log.</summary>
        public const int SlotPitch = 17;

        /// <summary>Height of a slot row.</summary>
        public const int SlotRow = 28;

        /// <summary>Height of the logs row.</summary>
        public const int LogRow = 20;

        /// <summary>Width of a vertical bar.</summary>
        public const int BarWidth = 6;

        /// <summary>Icon key: the vehicle popup's leave-all button (hover +1).</summary>
        public const int LeaveSprite = (int)ThingInfoIcon.Leave;

        /// <summary>Width of the vehicle button column (in the original: 27).</summary>
        public const int VehicleColumn = 27;

        /// <summary>Width of the house column.</summary>
        public const int HouseColumn = 27;

        /// <summary>Height of the stalk under the box.</summary>
        public const int StalkHeight = 34;

        /// <summary>Width of the stalk sprite.</summary>
        public const int StalkWidth = 16;

        /// <summary>Height of the person popup's bar (the original's command row, no commands yet).</summary>
        public const int PersonRow = 29;

        /// <summary>The cell of one command icon.</summary>
        public const int CommandCell = 24;

        /// <summary>Largest number of logs drawn (a wood pile can hold more).</summary>
        public const int MaxLogs = 24;

        /// <summary>Room for every part of the largest popup.</summary>
        public const int MaxParts = 128;

        private const int SlotW = 16;
        private const int SlotH = 23;
        private const int LogW = 16;
        private const int LogH = 15;
        private const int HouseW = 23;
        private const int MarkerW = 9;
        private const int TwoRowSlots = 8;
        private const int HouseInset = 3;

        /// <summary>
        /// Lays out <paramref name="info"/>: <paramref name="slotSprites"/> holds the sprite of each filled slot and
        /// <paramref name="selected"/> whether its person is selected; <paramref name="hoverSlot"/> (−1 none) and
        /// <paramref name="houseHover"/> light the module under the pointer, <paramref name="blink"/> is the dismantle blink.
        /// Returns the parts written; <paramref name="width"/> × <paramref name="height"/> is the box with the stalk.
        /// </summary>
        public static int Build(in ThingInfo info, ReadOnlySpan<int> slotSprites, ReadOnlySpan<bool> selected, int hoverSlot,
            bool houseHover, bool housePressed, bool blink, ThingInfoPart[] into, out int width, out int height)
        {
            return Build(info, slotSprites, selected, default, default, hoverSlot, houseHover, housePressed, blink, into, out width, out height);
        }

        /// <summary>
        /// As the other overload, with a person's command row: <paramref name="commandSprites"/> and their
        /// <paramref name="commandWidths"/> in order (2 + Σ(w + 1) + 2 wide, 29 high, icons from (2, 2), each over its dark
        /// shadow at (+1, +1); the popup measured 8 icons of 24 wide plus 12).
        /// </summary>
        public static int Build(in ThingInfo info, ReadOnlySpan<int> slotSprites, ReadOnlySpan<bool> selected,
            ReadOnlySpan<int> commandSprites, ReadOnlySpan<int> commandWidths, int hoverSlot, bool houseHover, bool housePressed, bool blink,
            ThingInfoPart[] into, out int width, out int height, int hoverOrder = -1)
        {
            int count = 0;
            int bars = Count(info.BirthMax) + Count(info.UpgradeMax) + Count(info.HealthMax) + Count(info.WorshipMax);
            int n = Math.Max(0, info.Slots);
            n = n >= TwoRowSlots ? (n + 1) & ~1 : n; // two rows from 8, rounded up to even
            int rows = n == 0 ? 0 : n < TwoRowSlots ? 1 : 2;
            bool houseInRow = info.House && n >= TwoRowSlots;
            int houseSlot = houseInRow ? 1 : 0;
            int slotsW = n == 0 ? 0 : n < TwoRowSlots ? (n * SlotPitch) + 4 : (((n / 2) + houseSlot) * SlotPitch) + 4;
            int logs = Math.Min(MaxLogs, Math.Max(0, info.Logs));
            int logsW = logs > 0 ? (logs * SlotPitch) + 4 : 0;
            int middle = Math.Max(slotsW, logsW);
            int houseW = info.House && n < TwoRowSlots ? HouseColumn : 0;
            int leaveW = info.LeaveButton ? VehicleColumn : 0;
            int commands = Math.Min(commandSprites.Length, commandWidths.Length);
            int commandW = 0;
            for (int c = 0; c < commands; c++)
            {
                commandW += commandWidths[c] + 1;
            }

            commandW = commands > 0 ? commandW + 4 : 0;
            int contentW = (bars * BarWidth) + commandW + middle + houseW + leaveW;
            int logRow = logs > 0 ? LogRow : 0;
            int bodyH = (rows * SlotRow) + logRow;
            if (houseW > 0 || leaveW > 0)
            {
                bodyH = Math.Max(bodyH, SlotRow);
            }

            if ((bodyH == 0 && bars > 0) || commandW > 0)
            {
                bodyH = Math.Max(bodyH, PersonRow);
            }

            int trainTop = info.TrainMax > 0 ? BarWidth : 0;
            int top = trainTop + (info.BuildingHealthMax > 0 ? BarWidth : 0);
            int measured = commands > 0 ? (bars * BarWidth) + (CommandSlots * CommandCell) + 12 : contentW;
            int contentDrawn = Math.Max(measured, contentW);
            int boxW = Math.Max(8, (contentDrawn + 7) & ~7);
            width = boxW;
            height = top + bodyH + StalkHeight;
            int x0 = (boxW - contentDrawn) / 2;
            int x = (boxW - contentW) / 2;
            if (trainTop > 0)
            {
                // Kind 5's training bar: on top, as wide as the content, in the owner's colour.
                Add(into, ref count, Bar(ThingInfoPartKind.TrainingBar, x0, 0, contentDrawn, trainTop, info.Owner.Raw, info.Train, info.TrainMax));
            }

            if (info.BuildingHealthMax > 0)
            {
                // The 1.5's building health bar: as wide as the content, at its left edge (not the rounded box).
                Add(into, ref count, Bar(ThingInfoPartKind.HealthBar, x0, trainTop, contentDrawn, BarWidth, BuildingHealthTint, info.BuildingHealth,
                    info.BuildingHealthMax));
            }

            if (info.BirthMax > 0)
            {
                Add(into, ref count, Bar(ThingInfoPartKind.Bar, x, top, BarWidth, bodyH, BirthTint, info.Birth, info.BirthMax));
                x += BarWidth;
            }

            if (info.UpgradeMax > 0)
            {
                Add(into, ref count, Bar(ThingInfoPartKind.Bar, x, top, BarWidth, bodyH, UpgradeTint, info.Upgrade, info.UpgradeMax));
                x += BarWidth;
            }

            if (info.HealthMax > 0)
            {
                Add(into, ref count, Bar(ThingInfoPartKind.Bar, x, top, BarWidth, bodyH, HealthTint, info.Health, info.HealthMax));
                x += BarWidth;
            }

            if (info.WorshipMax > 0)
            {
                Add(into, ref count, Bar(ThingInfoPartKind.Bar, x, top, BarWidth, bodyH, WorshipTint, info.Worship, info.WorshipMax));
                x += BarWidth;
            }

            if (commandW > 0)
            {
                Add(into, ref count, Box(x, top, commandW, bodyH));
                int ix = x + 2;
                for (int c = 0; c < commands; c++)
                {
                    if (c == hoverOrder)
                    {
                        Add(into, ref count, new ThingInfoPart
                        {
                            Kind = ThingInfoPartKind.Highlight, X = ix, Y = top + 2, W = commandWidths[c], H = CommandCell, Slot = -1, Order = c + 1,
                        });
                    }

                    ThingInfoPart icon = Icon(ix, top + 2, commandWidths[c], CommandCell, commandSprites[c], false, -1);
                    icon.DarkShadow = true;
                    icon.Order = c + 1;
                    Add(into, ref count, icon);
                    ix += commandWidths[c] + 1;
                }

                x += commandW;
            }

            for (int r = 0; r < rows; r++)
            {
                int y = top + (r * SlotRow);
                // The row's slots: all of them in one row; with the house in the first row, n/2 − 1 there and n/2 + 1 under it.
                int first = r == 0 ? 0 : RowSlots(n, houseInRow, 0);
                int inRow = RowSlots(n, houseInRow, r);
                int rowW = r == 0 && houseInRow ? middle - HouseColumn : middle;
                Add(into, ref count, Box(x, y, rowW, SlotRow));
                int start = x + 1 + ((rowW - ((inRow * SlotPitch) + 4)) / 2);
                for (int s = first; s < first + inRow; s++)
                {
                    int ix = start + ((s - first) * SlotPitch);
                    int iy = y + 1;
                    bool filled = s < info.Filled && s < slotSprites.Length;
                    if (s == hoverSlot)
                    {
                        Add(into, ref count, new ThingInfoPart { Kind = ThingInfoPartKind.Highlight, X = ix, Y = iy, W = SlotW, H = SlotH, Slot = s });
                    }

                    // An empty worship slot: a see-through shaman where only shamans worship, else a see-through brave; while
                    // the trigger rests, a solid brave over its shadow.
                    bool solid = filled || info.Resting;
                    Add(into, ref count, new ThingInfoPart
                    {
                        Kind = solid ? ThingInfoPartKind.Icon : ThingInfoPartKind.Silhouette,
                        X = ix,
                        Y = iy,
                        W = SlotW,
                        H = SlotH,
                        Sprite = filled ? slotSprites[s] : info.ShamanSlots && !info.Resting ? ShamanSprite : BraveSprite,
                        Shadow = solid,
                        Slot = filled ? s : -1,
                        PersonSlot = true,
                    });
                    if (filled && s < selected.Length && selected[s])
                    {
                        Add(into, ref count, Icon(ix + ((SlotW - MarkerW) / 2), y, MarkerW, 7, SelectedSprite, false, s));
                    }
                }

                if (r == 0 && houseInRow)
                {
                    // The house's own box at the end of the first row.
                    Add(into, ref count, Box(x + rowW, y, HouseColumn, SlotRow));
                    House(info, x + rowW + HouseInset, y + HouseInset, houseHover, housePressed, blink, into, ref count);
                }
            }

            if (logs > 0)
            {
                // The logs row spans the house column too; its logs are centred in the middle column.
                int y = top + (rows * SlotRow);
                int rowW = middle + houseW;
                Add(into, ref count, Box(x, y, rowW, LogRow));
                int start = x + 2 + ((middle - logsW) / 2);
                for (int l = 0; l < logs; l++)
                {
                    bool has = l < info.LogsFilled;
                    Add(into, ref count, new ThingInfoPart
                    {
                        Kind = has ? ThingInfoPartKind.Icon : ThingInfoPartKind.Silhouette,
                        X = start + (l * SlotPitch),
                        Y = y + 2,
                        W = LogW,
                        H = LogH,
                        Sprite = LogSprite,
                        Shadow = has,
                        Slot = -1,
                    });
                }
            }

            x += middle;
            if (houseW > 0)
            {
                Add(into, ref count, Box(x, top, houseW, SlotRow));
                House(info, x + HouseInset, top + HouseInset, houseHover, housePressed, blink, into, ref count);
            }

            x += houseW;
            if (leaveW > 0)
            {
                // Kind 9's vehicle column after the slot row: sprite 60, 61 hovered, greyed while the disembark point is not
                // valid.
                Add(into, ref count, Box(x, top, leaveW, SlotRow));
                int bx = x + HouseInset;
                int by = top + HouseInset;
                if (houseHover && info.LeaveReady)
                {
                    Add(into, ref count, new ThingInfoPart { Kind = ThingInfoPartKind.Highlight, X = bx, Y = by, W = HouseW, H = HouseW, Slot = -1, Leave = true });
                }

                ThingInfoPart button = Icon(bx, by, HouseW, HouseW, LeaveSprite + (houseHover && info.LeaveReady ? 1 : 0), info.LeaveReady, -1);
                button.Leave = true;
                button.Greyed = !info.LeaveReady;
                Add(into, ref count, button);
            }

            Add(into, ref count, Icon((boxW - StalkWidth) / 2, top + bodyH, StalkWidth, StalkHeight, StalkSprite, false, -1));
            return count;
        }

        // Slots in row r: one row under 8; with the house n/2 − 1 then n/2 + 1, else n/2 each.
        private static int RowSlots(int n, bool houseInRow, int r) =>
            n < TwoRowSlots ? n : houseInRow ? (r == 0 ? (n / 2) - 1 : (n / 2) + 1) : n / 2;

        /// <summary>Hit test: the part under (<paramref name="px"/>, <paramref name="py"/>) that takes clicks, or −1.</summary>
        public static int HitTest(ReadOnlySpan<ThingInfoPart> parts, int px, int py)
        {
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                ThingInfoPart part = parts[i];
                if ((part.Slot >= 0 || part.House || part.Leave || part.Order > 0) && px >= part.X && py >= part.Y && px < part.X + part.W && py < part.Y + part.H)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void House(in ThingInfo info, int x, int y, bool hover, bool pressed, bool blink, ThingInfoPart[] into,
            ref int count)
        {
            if (hover)
            {
                Add(into, ref count, new ThingInfoPart { Kind = ThingInfoPartKind.Highlight, X = x, Y = y, W = HouseW, H = HouseW, Slot = -1, House = true });
            }

            int sprite = info.Dismantling ? DismantleSprite + (blink ? 1 : 0) : HouseSprite + (pressed ? 2 : hover ? 1 : 0);
            ThingInfoPart part = Icon(x, y, HouseW, HouseW, sprite, true, -1);
            part.House = true;
            Add(into, ref count, part);
        }

        private static ThingInfoPart Box(int x, int y, int w, int h) =>
            new ThingInfoPart { Kind = ThingInfoPartKind.Box, X = x, Y = y, W = w, H = h, Slot = -1 };

        private static ThingInfoPart Icon(int x, int y, int w, int h, int sprite, bool shadow, int slot) =>
            new ThingInfoPart { Kind = ThingInfoPartKind.Icon, X = x, Y = y, W = w, H = h, Sprite = sprite, Shadow = shadow, Slot = slot };

        private static ThingInfoPart Bar(ThingInfoPartKind kind, int x, int y, int w, int h, int tint, int value, int max) =>
            new ThingInfoPart { Kind = kind, X = x, Y = y, W = w, H = h, Tint = tint, Value = Math.Max(0, Math.Min(value, max)), Max = max, Slot = -1 };

        private static void Add(ThingInfoPart[] into, ref int count, in ThingInfoPart part)
        {
            if (count < into.Length)
            {
                into[count++] = part;
            }
        }

        // A call, not ?: inside the + chain: IL2CPP miscompiles a ?: after a computed operand (plan F18.1 P2).
        private static int Count(int max) => max > 0 ? 1 : 0;
    }
}
