using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Tribes;
using Populous.UI.Buildings;
using Populous.UI.Hud;
using Populous.UI.Text;
using Populous.UI.Theme;

namespace Populous.UI.Slots.Sources
{
    /// <summary>
    /// The followers page: a table of follower types × buckets read from <see cref="FollowerCensus"/>. Rows come from
    /// <c>hud.json</c> (<c>selected</c>, <c>idle</c>, <c>housed</c>, <c>busy</c>, then one per vehicle: <c>boats</c> → vehicle
    /// <c>boat</c>, …). A cell is a small frame with the row's silhouette (<c>cell-&lt;row&gt;</c>, 4 px above the centre) and
    /// its count when non-zero; frame and silhouette are ghosted when the tribe has none of the column's type. A vehicle row
    /// shows only while the tribe can build its hut or has people in it. Item = row × types + column (columns in the original's
    /// order); <see cref="ItemOf"/> gives the press's (unit, bucket).
    /// </summary>
    public sealed class FollowerSlotSource : ISlotSource, ISlotTable, ISlotArrangeable
    {
        /// <summary>The kind in <c>hud.json</c>.</summary>
        public const string SourceKind = "followers";

        private static readonly string[] FixedRows = { "selected", "idle", "housed", "busy" };

        private readonly List<string> _rowNames = new List<string>();
        private int[] _buckets = Array.Empty<int>();
        private string[] _rowIcons = Array.Empty<string>();
        private string[] _cellIcons = Array.Empty<string>();
        private string[] _rowHuts = Array.Empty<string>();
        private IReadOnlyList<IReadOnlyList<string>> _layout = Array.Empty<IReadOnlyList<string>>();
        private TextKey[] _tooltips = Array.Empty<TextKey>();
        private TextKey[] _rowTooltips = Array.Empty<TextKey>();
        private object _definitions;
        private int[] _columns = Array.Empty<int>();
        private int _types;

        /// <inheritdoc/>
        public string Kind => SourceKind;

        /// <inheritdoc/>
        public HudDataKind Stamp => HudDataKind.Census;

        /// <inheritdoc/>
        public int RowCount => _buckets.Length;

        /// <inheritdoc/>
        public void BindRows(IReadOnlyList<string> rows)
        {
            _rowNames.Clear();
            if (rows != null)
            {
                _rowNames.AddRange(rows);
            }

            _definitions = null; // resolve the buckets again
        }

        /// <inheritdoc/>
        public void BindSlots(IReadOnlyList<IReadOnlyList<string>> slots)
        {
            _layout = slots ?? Array.Empty<IReadOnlyList<string>>();
            _definitions = null; // order the columns again
        }

        /// <inheritdoc/>
        public int ColumnCount(HudContext context)
        {
            Bind(context);
            return _types;
        }

        /// <inheritdoc/>
        public string RowIcon(int row) => (uint)row < (uint)_rowIcons.Length ? _rowIcons[row] : null;

        /// <inheritdoc/>
        public TextKey RowTooltip(int row) => (uint)row < (uint)_rowTooltips.Length ? _rowTooltips[row] : default;

        /// <inheritdoc/>
        public bool IsVehicleRow(int row) => (uint)row < (uint)_buckets.Length && _buckets[row] >= (int)FollowerBucket.FirstVehicle;

        /// <inheritdoc/>
        public bool RowShown(HudContext context, int row)
        {
            Bind(context);
            if (!IsVehicleRow(row))
            {
                return (uint)row < (uint)_buckets.Length;
            }

            FollowerCensus census = context.World.Census;
            TribeId tribe = context.World.LocalTribe;
            if (census.Count(tribe, _buckets[row]) > 0)
            {
                return true;
            }

            return _rowHuts[row] != null && BuildingBarOrder.StateOf(context.World.View, tribe, _rowHuts[row]) == BuildingButtonState.Available;
        }

        /// <inheritdoc/>
        public int Capacity(HudContext context)
        {
            Bind(context);
            return _types * _buckets.Length;
        }

        /// <summary>The key of row <paramref name="row"/>'s header cell (after the type cells).</summary>
        public int HeaderKey(HudContext context, int row) => Capacity(context) + row;

        /// <summary>
        /// The unit definition index (or <see cref="Simulation.Commands.Selection.SelectByQueryCommand.AnyType"/> for a row
        /// header, <see cref="HeaderKey"/>) and census bucket of item <paramref name="item"/>; false when out of range.
        /// </summary>
        public bool ItemOf(HudContext context, int item, out int type, out int bucket)
        {
            type = Simulation.Commands.Selection.SelectByQueryCommand.AnyType;
            bucket = -1;
            Bind(context);
            FollowerCensus census = context?.World?.Census;
            int cells = _types * _buckets.Length;
            if (census == null || _types == 0 || (uint)item >= (uint)(cells + _buckets.Length))
            {
                return false;
            }

            if (item >= cells)
            {
                bucket = _buckets[item - cells];
                return bucket >= 0;
            }

            type = census.TypeAt(_columns[item % _types]).Value;
            bucket = _buckets[item / _types];
            return bucket >= 0;
        }

        /// <inheritdoc/>
        public void Fill(HudContext context, SlotPointer pointer, Span<SlotModel> slots)
        {
            Bind(context);
            FollowerCensus census = context?.World?.Census;
            TribeId tribe = context?.World != null ? context.World.LocalTribe : default;
            int n = Math.Min(Capacity(context), slots.Length);
            for (int i = 0; i < n; i++)
            {
                int column = i % _types;
                int type = _columns[column];
                int row = i / _types;
                int bucket = _buckets[row];
                int count = census != null && bucket >= 0 ? census.Count(tribe, type, bucket) : 0;
                bool none = census == null || TypeTotal(census, tribe, type) == 0;
                ref SlotModel slot = ref slots[i];
                slot = default;
                slot.Key = i;
                slot.State = count > 0 ? SlotState.On : SlotState.Off;
                slot.Frame = i == pointer.Held ? SlotFrame.Pressed : i == pointer.Hovered ? SlotFrame.Hover : SlotFrame.Normal;
                slot.Icon = _cellIcons[row];
                slot.IconRise = 4;
                slot.Count = count;
                slot.Faded = none;
                slot.IconFaded = none;
                slot.AltCount = 1;
                slot.Tooltip = i < _tooltips.Length ? _tooltips[i] : default;
            }
        }

        /// <inheritdoc/>
        public string FramePrefix(in SlotModel slot) =>
            slot.Frame == SlotFrame.Pressed ? HudPieces.SmallFrameHeld : slot.Frame == SlotFrame.Hover ? HudPieces.SmallFrameHover : HudPieces.SmallFrame;

        /// <summary>
        /// Everyone of type <paramref name="type"/> (census index) but the selected bucket (a selected person counts twice: once in
        /// its own bucket): the totals row's count.
        /// </summary>
        public static int TypeTotal(FollowerCensus census, TribeId tribe, int type)
        {
            int n = 0;
            for (int b = (int)FollowerBucket.Idle; b < census.BucketCount; b++)
            {
                n += census.Count(tribe, type, b);
            }

            return n;
        }

        /// <inheritdoc/>
        public void Press(HudContext context, int key, SlotAction action, ISlotActions actions)
        {
            if ((uint)key < (uint)(Capacity(context) + _buckets.Length))
            {
                actions?.Press(SourceKind, key, action); // a type cell or a row header (HeaderKey)
            }
        }

        // Types, icons and buckets, when the definitions or the rows change (a new match, a new layout).
        private void Bind(HudContext context)
        {
            IWorldView world = context?.World?.View;
            FollowerCensus census = context?.World?.Census;
            if (world == null || census == null)
            {
                _types = 0;
                _definitions = null;
                return;
            }

            if (ReferenceEquals(_definitions, world.Definitions.Source))
            {
                return;
            }

            _definitions = world.Definitions.Source;
            _types = census.TypeCount;
            _columns = Order(world, census, _layout);
            IReadOnlyList<string> rows = _rowNames.Count > 0 ? (IReadOnlyList<string>)_rowNames : DefaultRows(world);
            _buckets = new int[rows.Count];
            _rowIcons = new string[rows.Count];
            _cellIcons = new string[rows.Count];
            _rowHuts = new string[rows.Count];
            for (int r = 0; r < rows.Count; r++)
            {
                _buckets[r] = BucketOf(world, rows[r]);
                _rowIcons[r] = "row-" + rows[r];
                _cellIcons[r] = "cell-" + rows[r];
                _rowHuts[r] = HutOf(world, _buckets[r]);
            }

            // The original's texts per row and type (777–812), the row's header = its "Followers" cell.
            _tooltips = new TextKey[rows.Count * _types];
            _rowTooltips = new TextKey[rows.Count];
            for (int r = 0; r < rows.Count; r++)
            {
                _rowTooltips[r] = PanelTooltipTexts.Follower(rows[r], true, default, null);
                for (int c = 0; c < _types; c++)
                {
                    ref readonly Simulation.Definitions.UnitStats unit = ref world.Definitions.Unit(census.TypeAt(_columns[c]));
                    _tooltips[(r * _types) + c] = PanelTooltipTexts.Follower(rows[r], false, unit.Role, unit.Id);
                }
            }
        }

        // The building whose hut makes a vehicle row's vehicle (boat → boathouse, balloon → balloon-hut); null none.
        private static string HutOf(IWorldView world, int bucket)
        {
            int vehicle = bucket - (int)FollowerBucket.FirstVehicle;
            if (vehicle < 0 || vehicle >= world.Definitions.VehicleCount)
            {
                return null;
            }

            string id = world.Definitions.Vehicle(DefinitionIndex.FromInt(vehicle)).Id;
            foreach (string b in BuildingBarOrder.Ids)
            {
                if (b.StartsWith(id, StringComparison.Ordinal))
                {
                    return b;
                }
            }

            return null;
        }

        /// <summary>
        /// The census types in column order (the followers page and the totals row): the page's <c>slots</c> first (gaps closed
        /// up), then the rest in the original's order (brave, warrior, firewarrior, preacher, spy, then mod types by
        /// definition). Once per match.
        /// </summary>
        public static int[] Order(IWorldView world, FollowerCensus census, IReadOnlyList<IReadOnlyList<string>> slots)
        {
            int types = census?.TypeCount ?? 0;
            var byRank = new int[types];
            for (int t = 0; t < types; t++)
            {
                byRank[t] = t;
            }

            Array.Sort(byRank, (a, b) =>
            {
                int ra = DisplayRank(world.Definitions.Unit(census.TypeAt(a)).Role);
                int rb = DisplayRank(world.Definitions.Unit(census.TypeAt(b)).Role);
                return ra != rb ? ra.CompareTo(rb) : a.CompareTo(b);
            });
            var ids = new string[types];
            for (int i = 0; i < types; i++)
            {
                ids[i] = world.Definitions.Unit(census.TypeAt(byRank[i])).Id;
            }

            var arrangement = new SlotArrangement();
            arrangement.Arrange(slots, ids);
            var order = new int[types];
            int n = 0;
            for (int s = 0; s < arrangement.SlotCount; s++)
            {
                for (int m = 0; m < arrangement.CountOf(s); m++)
                {
                    order[n++] = byRank[arrangement.Member(s, m)];
                }
            }

            return order;
        }

        private static List<string> DefaultRows(IWorldView world)
        {
            var rows = new List<string>(FixedRows);
            for (int v = 0; v < world.Definitions.VehicleCount; v++)
            {
                rows.Add(world.Definitions.Vehicle(DefinitionIndex.FromInt(v)).Id + "s");
            }

            return rows;
        }

        // A row name's bucket: the four fixed rows, else the vehicle named by it (plural "boats" or singular "boat"); −1 none.
        private static int BucketOf(IWorldView world, string row)
        {
            int fixedRow = Array.IndexOf(FixedRows, row);
            if (fixedRow >= 0)
            {
                return fixedRow;
            }

            for (int v = 0; v < world.Definitions.VehicleCount; v++)
            {
                string id = world.Definitions.Vehicle(DefinitionIndex.FromInt(v)).Id;
                if (row == id || row == id + "s")
                {
                    return FollowerCensus.VehicleBucket(DefinitionIndex.FromInt(v));
                }
            }

            return -1;
        }

        /// <summary>The original's on-screen order of follower types: brave, warrior, firewarrior, preacher, spy,
        /// others.</summary>
        public static int DisplayRank(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Brave: return 0;
                case UnitRole.Warrior: return 1;
                case UnitRole.Firewarrior: return 2;
                case UnitRole.Preacher: return 3;
                case UnitRole.Spy: return 4;
                default: return 5;
            }
        }

        /// <summary>The icon stem of a role (<c>count-&lt;stem&gt;</c>).</summary>
        public static string RoleIcon(UnitRole role)
        {
            switch (role)
            {
                case UnitRole.Warrior: return "warrior";
                case UnitRole.Preacher: return "preacher";
                case UnitRole.Spy: return "spy";
                case UnitRole.Firewarrior: return "firewarrior";
                default: return "brave";
            }
        }
    }
}
