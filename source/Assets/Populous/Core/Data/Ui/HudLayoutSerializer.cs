using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Ui
{
    /// <summary>
    /// <see cref="HudLayout"/> ⇄ BinJson2 DOM ⇄ indented JSON (<c>Content/Ui/hud.json</c>) or the baked <c>.bjson</c>. Format
    /// <c>populous.ui.hud</c> (kind "PUIH"), version 1 (plan F13.3). Page sources are checked against the slot sources the
    /// game knows, so a typo fails at load, not as an empty page.
    /// </summary>
    public static class HudLayoutSerializer
    {
        /// <summary>Layout version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ui.hud";

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PUIH");

        /// <summary>The slot sources of the base game.</summary>
        public static readonly IReadOnlyCollection<string> BaseSources = new[] { "spells", "buildings", "followers" };

        private const string TypesPlusOne = "types+1";
        private const string Auto = "auto";

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "panel", "blocks", "tabs", "pages" };
        private static readonly string[] PanelKeys = { "width", "pagerWidth" };
        private static readonly string[] BlockKeys = { "kind", "rect" };
        private static readonly string[] TabKeys = { "y", "size", "start" };
        private static readonly string[] PageKeys = { "id", "source", "cell", "gap", "columns", "rows", "fill", "rowAlign", "slots" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(HudLayout value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var panel = new BJObject();
            panel.Add("width", value.PanelWidth);
            panel.Add("pagerWidth", value.PagerWidth);
            root.Add("panel", panel);
            var blocks = new BJArray(value.Blocks.Count);
            foreach (HudBlockLayout b in value.Blocks)
            {
                var dom = new BJObject();
                dom.Add("kind", b.Kind);
                dom.Add("rect", Ints(b.X, b.Y, b.Width, b.Height));
                blocks.Add(dom);
            }

            root.Add("blocks", blocks);
            var tabs = new BJObject();
            tabs.Add("y", value.TabY);
            tabs.Add("size", Ints(value.TabWidth, value.TabHeight));
            tabs.Add("start", value.StartPage);
            root.Add("tabs", tabs);
            var pages = new BJArray(value.Pages.Count);
            foreach (HudPageLayout p in value.Pages)
            {
                var dom = new BJObject();
                dom.Add("id", p.Id);
                dom.Add("source", p.Source);
                dom.Add("cell", Ints(p.CellWidth, p.CellHeight));
                dom.Add("gap", Ints(p.GapX, p.GapY));
                if (p.Columns == HudPageLayout.ColumnsPerType)
                {
                    dom.Add("columns", TypesPlusOne);
                }
                else if (p.Columns == 0)
                {
                    dom.Add("columns", Auto);
                }
                else
                {
                    dom.Add("columns", p.Columns);
                }

                if (p.RowNames.Count > 0)
                {
                    var names = new BJArray(p.RowNames.Count);
                    foreach (string n in p.RowNames)
                    {
                        names.Add(n);
                    }

                    dom.Add("rows", names);
                }
                else
                {
                    dom.Add("rows", p.Rows);
                }

                dom.Add("fill", p.Fill == HudFill.BottomUp ? "bottom-up" : "top-down");
                dom.Add("rowAlign", p.RowAlign == HudRowAlign.Left ? "left" : p.RowAlign == HudRowAlign.Right ? "right" : "centre");
                if (p.Slots.Count > 0)
                {
                    var slots = new BJArray(p.Slots.Count);
                    foreach (IReadOnlyList<string> slot in p.Slots)
                    {
                        var ids = new BJArray(slot.Count);
                        foreach (string id in slot)
                        {
                            ids.Add(id);
                        }

                        slots.Add(ids);
                    }

                    dom.Add("slots", slots);
                }

                pages.Add(dom);
            }

            root.Add("pages", pages);
            return root;
        }

        /// <summary>Reads a layout; <paramref name="sources"/> = the slot source kinds known (null: <see cref="BaseSources"/>).</summary>
        public static HudLayout FromDom(BJObject root, ContentTrust trust, IReadOnlyCollection<string> sources = null)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            sources = sources ?? BaseSources;
            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJObject panel = DomFields.RequiredObject(root, "panel", string.Empty);
            DomFields.CheckKeys(panel, "panel", trust, PanelKeys);
            int width = DomFields.RequiredInt(panel, "width", "panel", 16, 640);
            int pager = DomFields.OptionalInt(panel, "pagerWidth", "panel", 12, 0, 64);

            BJArray blockArray = DomFields.RequiredArray(root, "blocks", string.Empty);
            var blocks = new HudBlockLayout[blockArray.Count];
            for (int i = 0; i < blocks.Length; i++)
            {
                string path = DomFields.Index("blocks", i);
                BJObject dom = DomFields.AsObject(blockArray[i], path);
                DomFields.CheckKeys(dom, path, trust, BlockKeys);
                int[] r = IntsOf(dom, "rect", path, 4);
                blocks[i] = new HudBlockLayout(DomFields.RequiredString(dom, "kind", path), r[0], r[1], r[2], r[3]);
            }

            BJObject tabs = DomFields.RequiredObject(root, "tabs", string.Empty);
            DomFields.CheckKeys(tabs, "tabs", trust, TabKeys);
            int[] size = IntsOf(tabs, "size", "tabs", 2);

            BJArray pageArray = DomFields.RequiredArray(root, "pages", string.Empty);
            var pages = new HudPageLayout[pageArray.Count];
            for (int i = 0; i < pages.Length; i++)
            {
                string path = DomFields.Index("pages", i);
                BJObject dom = DomFields.AsObject(pageArray[i], path);
                DomFields.CheckKeys(dom, path, trust, PageKeys);
                string source = DomFields.RequiredString(dom, "source", path);
                if (!Contains(sources, source))
                {
                    throw new ContentFormatException(DomFields.Path(path, "source"), "unknown slot source \"" + source + "\"");
                }

                int[] cell = IntsOf(dom, "cell", path, 2);
                int[] gap = dom.TryGetValue("gap", out BJValue g) && !g.IsNull ? IntsOf(dom, "gap", path, 2) : new[] { 0, 0 };
                int columns = Columns(dom, path);
                RowsOf(dom, path, out int rows, out string[] rowNames);
                pages[i] = new HudPageLayout(
                    DomFields.RequiredString(dom, "id", path), source, cell[0], cell[1], gap[0], gap[1], columns, rows, rowNames,
                    FillOf(DomFields.OptionalString(dom, "fill", path, "top-down"), DomFields.Path(path, "fill")),
                    AlignOf(DomFields.OptionalString(dom, "rowAlign", path, "centre"), DomFields.Path(path, "rowAlign")),
                    SlotsOf(dom, path));
            }

            string start = DomFields.OptionalString(tabs, "start", "tabs", pages.Length > 0 ? pages[0].Id : string.Empty);
            var layout = new HudLayout(width, pager, DomFields.RequiredInt(tabs, "y", "tabs"), size[0], size[1], start, blocks, pages);
            if (pages.Length > 0 && layout.Page(start) == null)
            {
                throw new ContentFormatException("tabs.start", "no page \"" + start + "\"");
            }

            return layout;
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(HudLayout value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads a layout from JSON.</summary>
        public static HudLayout FromJson(string json, ContentTrust trust, IReadOnlyCollection<string> sources = null) =>
            FromDom(ContentJson.Read(json, trust), trust, sources);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(HudLayout value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads a baked layout.</summary>
        public static HudLayout FromBinary(ReadOnlySpan<byte> file, ContentTrust trust, IReadOnlyCollection<string> sources = null) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust, sources);

        private static int Columns(BJObject dom, string path)
        {
            string p = DomFields.Path(path, "columns");
            BJValue v = DomFields.Required(dom, "columns", path);
            if (v.IsString)
            {
                string s = DomFields.AsString(v, p);
                return s == TypesPlusOne ? HudPageLayout.ColumnsPerType
                    : s == Auto ? 0 : throw new ContentFormatException(p, "expected a number, \"auto\" or \"types+1\"");
            }

            return DomFields.InRange(DomFields.AsInt(v, p), 1, 32, p);
        }

        private static void RowsOf(BJObject dom, string path, out int rows, out string[] names)
        {
            string p = DomFields.Path(path, "rows");
            BJValue v = DomFields.Required(dom, "rows", path);
            if (v.IsArray)
            {
                BJArray a = DomFields.AsArray(v, p);
                names = new string[a.Count];
                for (int i = 0; i < names.Length; i++)
                {
                    names[i] = DomFields.AsString(a[i], DomFields.Index(p, i));
                }

                rows = DomFields.InRange(names.Length, 1, 32, p);
                return;
            }

            names = Array.Empty<string>();
            rows = DomFields.InRange(DomFields.AsInt(v, p), 1, 32, p);
        }

        // "slots": [["a", "b"], [], ["c"]]: ids per slot in fill order (at most 1,024 slots of 16 ids).
        private static IReadOnlyList<string>[] SlotsOf(BJObject dom, string path)
        {
            if (!dom.TryGetValue("slots", out BJValue v) || v.IsNull)
            {
                return Array.Empty<IReadOnlyList<string>>();
            }

            string p = DomFields.Path(path, "slots");
            BJArray a = DomFields.AsArray(v, p);
            DomFields.InRange(a.Count, 0, 1024, p);
            var slots = new IReadOnlyList<string>[a.Count];
            for (int i = 0; i < slots.Length; i++)
            {
                string sp = DomFields.Index(p, i);
                BJArray ids = DomFields.AsArray(a[i], sp);
                DomFields.InRange(ids.Count, 0, 16, sp);
                var list = new string[ids.Count];
                for (int j = 0; j < list.Length; j++)
                {
                    string id = DomFields.AsString(ids[j], DomFields.Index(sp, j));
                    list[j] = string.IsNullOrEmpty(id) ? throw new ContentFormatException(DomFields.Index(sp, j), "empty id") : id;
                }

                slots[i] = list;
            }

            return slots;
        }

        private static HudFill FillOf(string s, string path) =>
            s == "bottom-up" ? HudFill.BottomUp : s == "top-down" ? HudFill.TopDown
            : throw new ContentFormatException(path, "expected \"top-down\" or \"bottom-up\"");

        private static HudRowAlign AlignOf(string s, string path) =>
            s == "centre" ? HudRowAlign.Centre : s == "left" ? HudRowAlign.Left : s == "right" ? HudRowAlign.Right
            : throw new ContentFormatException(path, "expected \"left\", \"centre\" or \"right\"");

        private static int[] IntsOf(BJObject obj, string key, string path, int count)
        {
            string p = DomFields.Path(path, key);
            BJArray a = DomFields.RequiredArray(obj, key, path);
            if (a.Count != count)
            {
                throw new ContentFormatException(p, "expected " + count + " numbers");
            }

            var values = new int[count];
            for (int i = 0; i < count; i++)
            {
                values[i] = DomFields.InRange(DomFields.AsInt(a[i], DomFields.Index(p, i)), -640, 640, p);
            }

            return values;
        }

        private static BJArray Ints(params int[] values)
        {
            var a = new BJArray(values.Length);
            foreach (int v in values)
            {
                a.Add(v);
            }

            return a;
        }

        private static bool Contains(IReadOnlyCollection<string> set, string value)
        {
            foreach (string s in set)
            {
                if (s == value)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
