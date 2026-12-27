using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Ui
{
    /// <summary>
    /// <see cref="ScreenCatalog"/> ⇄ BinJson2 DOM ⇄ JSON (<c>Content/Ui/screens.json</c>) or the baked <c>.bjson</c>. Format
    /// <c>populous.ui.screens</c> (kind "PUSC"), version 1 (plan F13.9a). Enum values are camelCase names
    /// (<c>tabbedForm</c>, <c>keyBind</c>…); defaults are not written.
    /// </summary>
    public static class ScreenCatalogSerializer
    {
        /// <summary>The most rows a seat table has (each row's cells are live widgets).</summary>
        public const int MaxSeatRows = 16;

        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ui.screens";

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PUSC");

        /// <summary>Deepest widget nesting (children, row templates).</summary>
        public const int MaxDepth = 8;

        /// <summary>Largest slider bound and step magnitude.</summary>
        public const int SliderLimit = 1000000;

        /// <summary>Largest in-game box side of a columns screen, px at the reference height.</summary>
        public const int MaxBoxSide = 8192;

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "boxes", "screens" };

        private static readonly string[] BoxKeys = { "context", "tiles", "opacity", "frame", "listTiles", "listOpacity", "dim", "shadowLength", "shadow", "inkRamp", "inkShadow", "inkShadowOffset", "inkFont" };

        private static readonly string[] Contexts = { "frontEnd", "inGame" };

        private static readonly string[] TileSets = { "feboxes", "slab", "none" };
        private static readonly string[] InkFonts = { "menu", "tooltip" };

        private static readonly string[] ScreenKeys =
        {
            "id", "template", "title", "background", "pausesGame", "modal", "width", "height", "header", "widgets", "tabs", "onBack", "confirm", "footer",
        };

        private static readonly string[] WidgetKeys =
        {
            "id", "kind", "label", "tooltip", "action", "confirm", "bind", "min", "max", "step", "options", "visibleIf", "enabledIf",
            "scroll", "scrollBar", "rowTemplate", "columns", "image", "rows", "children", "width", "header", "swatch", "optionIf", "mark",
        };

        private static readonly string[] Templates = { "list", "tabbedForm", "dialog", "gridPicker", "infoPanel", "backdrop", "columns", "roll" };

        private static readonly string[] Kinds =
        {
            "button", "toggle", "slider", "selector", "dropdown", "keyBind", "text", "image", "list", "grid", "separator", "scrollView", "table",
            "pane", "mapPreview", "seatTable", "iconToggleGrid", "swatchPicker", "numberInput", "textInput", "row", "chips", "cardList", "detail", "roll",
        };

        private static readonly string[] Axes = { "none", "vertical", "horizontal", "both" };

        private static readonly string[] BarModes = { "auto", "always", "never" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(ScreenCatalog value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            if (value.Boxes.Count > 0)
            {
                var boxes = new BJArray(value.Boxes.Count);
                foreach (BoxStyle b in value.Boxes)
                {
                    var dom = new BJObject();
                    dom.Add("context", Contexts[(int)b.Context]);
                    dom.Add("tiles", TileSets[(int)b.Tiles]);
                    dom.Add("opacity", b.Opacity);
                    dom.Add("frame", b.Frame);
                    dom.Add("listTiles", TileSets[(int)b.ListTiles]);
                    dom.Add("listOpacity", b.ListOpacity);
                    dom.Add("dim", b.Dim);
                    dom.Add("shadowLength", b.ShadowLength);
                    dom.Add("shadow", b.Shadow);
                    var ramp = new BJArray(b.InkRamp.Length);
                    foreach (uint c in b.InkRamp)
                    {
                        ramp.Add(Appearance.AppearanceSerializer.ColourText(c));
                    }

                    dom.Add("inkRamp", ramp);
                    dom.Add("inkShadow", Appearance.AppearanceSerializer.ColourText(b.InkShadow));
                    dom.Add("inkShadowOffset", b.InkShadowOffset);
                    dom.Add("inkFont", InkFonts[(int)b.InkFont]);
                    boxes.Add(dom);
                }

                root.Add("boxes", boxes);
            }

            var screens = new BJArray(value.Count);
            foreach (ScreenDef s in value.Screens)
            {
                screens.Add(ScreenToDom(s, true));
            }

            root.Add("screens", screens);
            return root;
        }

        /// <summary>Reads the catalog.</summary>
        /// <exception cref="ContentFormatException">A field is missing, unknown or out of range.</exception>
        public static ScreenCatalog FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "screens", string.Empty);
            var screens = new List<ScreenDef>(array.Count);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("screens", i);
                ScreenDef s = ScreenFromDom(DomFields.AsObject(array[i], path), path, trust, true);
                if (!ids.Add(s.Id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "\"" + s.Id + "\" twice");
                }

                screens.Add(s);
            }

            var styles = new List<BoxStyle>();
            BJArray boxArray = DomFields.OptionalArray(root, "boxes", string.Empty);
            for (int i = 0; boxArray != null && i < boxArray.Count; i++)
            {
                string path = DomFields.Index("boxes", i);
                BJObject dom = DomFields.AsObject(boxArray[i], path);
                DomFields.CheckKeys(dom, path, trust, BoxKeys);
                var context = (BoxContext)Name(dom, "context", path, Contexts, -1);
                BoxStyle d = BoxStyle.Default(context); // fields left out keep the original's look
                var style = new BoxStyle
                {
                    Context = context,
                    Tiles = (BoxTiles)Name(dom, "tiles", path, TileSets, -1),
                    Opacity = DomFields.OptionalInt(dom, "opacity", path, 255, 0, 255),
                    Frame = DomFields.OptionalBool(dom, "frame", path, d.Frame),
                    ListTiles = (BoxTiles)Name(dom, "listTiles", path, TileSets, (int)d.ListTiles),
                    ListOpacity = DomFields.OptionalInt(dom, "listOpacity", path, d.ListOpacity, 0, 255),
                    Dim = DomFields.OptionalInt(dom, "dim", path, d.Dim, 0, 255),
                    ShadowLength = DomFields.OptionalInt(dom, "shadowLength", path, d.ShadowLength, 0, 400),
                    Shadow = DomFields.OptionalInt(dom, "shadow", path, d.Shadow, 0, 8),
                    InkRamp = InkRamp(dom, path, d.InkRamp),
                    InkShadow = Appearance.AppearanceSerializer.ParseColour(
                        DomFields.OptionalString(dom, "inkShadow", path, Appearance.AppearanceSerializer.ColourText(d.InkShadow)), DomFields.Path(path, "inkShadow")),
                    InkShadowOffset = DomFields.OptionalInt(dom, "inkShadowOffset", path, d.InkShadowOffset, 0, 4),
                    InkFont = (InkFont)Name(dom, "inkFont", path, InkFonts, (int)d.InkFont),
                };
                if (styles.Exists(x => x.Context == style.Context))
                {
                    throw new ContentFormatException(DomFields.Path(path, "context"), "\"" + Contexts[(int)style.Context] + "\" twice");
                }

                styles.Add(style);
            }

            return new ScreenCatalog(screens, styles);
        }

        // 1–8 "#RRGGBB" bands, top first.
        private static uint[] InkRamp(BJObject dom, string path, uint[] fallback)
        {
            BJArray array = DomFields.OptionalArray(dom, "inkRamp", path);
            if (array == null)
            {
                return fallback;
            }

            string field = DomFields.Path(path, "inkRamp");
            if (array.Count < 1 || array.Count > 8)
            {
                throw new ContentFormatException(field, "expected 1 to 8 colours");
            }

            var ramp = new uint[array.Count];
            for (int i = 0; i < ramp.Length; i++)
            {
                string at = DomFields.Index(field, i);
                ramp[i] = Appearance.AppearanceSerializer.ParseColour(DomFields.AsString(array[i], at), at);
            }

            return ramp;
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(ScreenCatalog value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static ScreenCatalog FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(ScreenCatalog value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked file.</summary>
        public static ScreenCatalog FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        private static BJObject ScreenToDom(ScreenDef s, bool top)
        {
            var dom = new BJObject();
            dom.Add("id", s.Id);
            if (top || s.Template != ScreenTemplate.List)
            {
                dom.Add("template", Templates[(int)s.Template]);
            }

            AddString(dom, "title", s.Title);
            AddString(dom, "background", s.Background);
            if (s.PausesGame)
            {
                dom.Add("pausesGame", true);
            }

            if (s.Modal)
            {
                dom.Add("modal", true);
            }

            if (s.Width > 0)
            {
                dom.Add("width", s.Width);
            }

            if (s.Height > 0)
            {
                dom.Add("height", s.Height);
            }

            if (s.Header != null && s.Header.Count > 0)
            {
                dom.Add("header", WidgetsToDom(s.Header));
            }

            if (s.Widgets != null && s.Widgets.Count > 0)
            {
                dom.Add("widgets", WidgetsToDom(s.Widgets));
            }

            if (s.Tabs != null && s.Tabs.Count > 0)
            {
                var tabs = new BJArray(s.Tabs.Count);
                foreach (ScreenDef tab in s.Tabs)
                {
                    tabs.Add(ScreenToDom(tab, false));
                }

                dom.Add("tabs", tabs);
            }

            if (s.Footer != null && s.Footer.Count > 0)
            {
                dom.Add("footer", WidgetsToDom(s.Footer));
            }

            AddString(dom, "onBack", s.OnBack);
            AddString(dom, "confirm", s.Confirm);
            return dom;
        }

        private static BJArray WidgetsToDom(IReadOnlyList<WidgetDef> widgets)
        {
            var array = new BJArray(widgets.Count);
            foreach (WidgetDef w in widgets)
            {
                array.Add(WidgetToDom(w));
            }

            return array;
        }

        private static BJObject WidgetToDom(WidgetDef w)
        {
            var dom = new BJObject();
            AddString(dom, "id", w.Id);
            dom.Add("kind", Kinds[(int)w.Kind]);
            AddString(dom, "label", w.Label);
            AddString(dom, "tooltip", w.Tooltip);
            AddString(dom, "action", w.Action);
            AddString(dom, "confirm", w.Confirm);
            AddString(dom, "bind", w.Bind);
            if (w.Kind == WidgetKind.Slider)
            {
                dom.Add("min", w.Min);
                dom.Add("max", w.Max);
                dom.Add("step", w.Step);
            }
            else if (w.Kind == WidgetKind.ScrollView && w.Min > 0)
            {
                dom.Add("min", w.Min);
            }
            else if (w.Kind == WidgetKind.Pane && w.Max > 0)
            {
                dom.Add("max", w.Max);
            }

            if (w.Width != 0)
            {
                dom.Add("width", w.Width);
            }

            AddString(dom, "header", w.Header);
            AddString(dom, "swatch", w.Swatch);
            AddString(dom, "optionIf", w.OptionIf);
            AddString(dom, "mark", w.Mark);

            AddStrings(dom, "options", w.Options);
            AddString(dom, "visibleIf", w.VisibleIf);
            AddString(dom, "enabledIf", w.EnabledIf);
            if (w.Scroll != ScrollAxis.None)
            {
                dom.Add("scroll", Axes[(int)w.Scroll]);
            }

            if (w.ScrollBar != ScrollBarMode.Auto)
            {
                dom.Add("scrollBar", BarModes[(int)w.ScrollBar]);
            }

            if (w.RowTemplate != null)
            {
                dom.Add("rowTemplate", WidgetToDom(w.RowTemplate));
            }

            AddStrings(dom, "columns", w.Columns);
            AddString(dom, "image", w.Image);
            if (w.Rows != 0)
            {
                dom.Add("rows", w.Rows);
            }

            if (w.Children != null && w.Children.Count > 0)
            {
                dom.Add("children", WidgetsToDom(w.Children));
            }

            return dom;
        }

        private static ScreenDef ScreenFromDom(BJObject dom, string path, ContentTrust trust, bool top)
        {
            DomFields.CheckKeys(dom, path, trust, ScreenKeys);
            var s = new ScreenDef
            {
                Id = DomFields.RequiredString(dom, "id", path),
                Template = (ScreenTemplate)Name(dom, "template", path, Templates, top ? -1 : 0),
                Title = DomFields.OptionalString(dom, "title", path, null),
                Background = DomFields.OptionalString(dom, "background", path, null),
                PausesGame = DomFields.OptionalBool(dom, "pausesGame", path, false),
                Modal = DomFields.OptionalBool(dom, "modal", path, false),
                OnBack = DomFields.OptionalString(dom, "onBack", path, null),
                Confirm = DomFields.OptionalString(dom, "confirm", path, null),
                Widgets = WidgetsFromDom(dom, "widgets", path, trust, 0),
                Footer = WidgetsFromDom(dom, "footer", path, trust, 0),
                Header = WidgetsFromDom(dom, "header", path, trust, 0),
                Width = DomFields.OptionalInt(dom, "width", path, 0, 0, MaxBoxSide),
                Height = DomFields.OptionalInt(dom, "height", path, 0, 0, MaxBoxSide),
            };

            if ((s.Header.Count > 0 || s.Width > 0) && s.Template != ScreenTemplate.Columns)
            {
                throw new ContentFormatException(path, "only a columns screen has a header or a box width");
            }

            if (s.Height > 0 && s.Template != ScreenTemplate.Columns && s.Template != ScreenTemplate.InfoPanel)
            {
                throw new ContentFormatException(path, "only a columns or info panel screen has a box height");
            }

            if (s.Footer.Count > 0 && s.Template != ScreenTemplate.Columns && s.Template != ScreenTemplate.Backdrop)
            {
                throw new ContentFormatException(DomFields.Path(path, "footer"), "only a columns or backdrop screen has a footer");
            }

            BJArray tabs = DomFields.OptionalArray(dom, "tabs", path);
            if (tabs != null)
            {
                if (!top)
                {
                    throw new ContentFormatException(DomFields.Path(path, "tabs"), "a tab cannot have tabs");
                }

                var list = new List<ScreenDef>(tabs.Count);
                for (int i = 0; i < tabs.Count; i++)
                {
                    string tabPath = DomFields.Index(DomFields.Path(path, "tabs"), i);
                    list.Add(ScreenFromDom(DomFields.AsObject(tabs[i], tabPath), tabPath, trust, false));
                }

                s.Tabs = list;
            }

            if (s.Template == ScreenTemplate.TabbedForm && (s.Tabs == null || s.Tabs.Count == 0))
            {
                throw new ContentFormatException(DomFields.Path(path, "tabs"), "a tabbed form needs tabs");
            }

            return s;
        }

        private static IReadOnlyList<WidgetDef> WidgetsFromDom(BJObject dom, string key, string path, ContentTrust trust, int depth)
        {
            BJArray array = DomFields.OptionalArray(dom, key, path);
            if (array == null)
            {
                return Array.Empty<WidgetDef>();
            }

            var list = new List<WidgetDef>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                string wPath = DomFields.Index(DomFields.Path(path, key), i);
                list.Add(WidgetFromDom(DomFields.AsObject(array[i], wPath), wPath, trust, depth));
            }

            return list;
        }

        private static WidgetDef WidgetFromDom(BJObject dom, string path, ContentTrust trust, int depth)
        {
            if (depth > MaxDepth)
            {
                throw new ContentFormatException(path, "widgets nested deeper than " + MaxDepth);
            }

            DomFields.CheckKeys(dom, path, trust, WidgetKeys);
            var w = new WidgetDef
            {
                Id = DomFields.OptionalString(dom, "id", path, null),
                Kind = (WidgetKind)Name(dom, "kind", path, Kinds, -1),
                Label = DomFields.OptionalString(dom, "label", path, null),
                Tooltip = DomFields.OptionalString(dom, "tooltip", path, null),
                Action = DomFields.OptionalString(dom, "action", path, null),
                Confirm = DomFields.OptionalString(dom, "confirm", path, null),
                Bind = DomFields.OptionalString(dom, "bind", path, null),
                Options = Strings(dom, "options", path),
                VisibleIf = DomFields.OptionalString(dom, "visibleIf", path, null),
                EnabledIf = DomFields.OptionalString(dom, "enabledIf", path, null),
                Scroll = (ScrollAxis)Name(dom, "scroll", path, Axes, 0),
                ScrollBar = (ScrollBarMode)Name(dom, "scrollBar", path, BarModes, 0),
                Columns = Strings(dom, "columns", path),
                Image = DomFields.OptionalString(dom, "image", path, null),
                Rows = DomFields.OptionalInt(dom, "rows", path, 0, 0, 1000),
                Width = DomFields.OptionalInt(dom, "width", path, 0, 0, 16384),
                Header = DomFields.OptionalString(dom, "header", path, null),
                Swatch = DomFields.OptionalString(dom, "swatch", path, null),
                OptionIf = DomFields.OptionalString(dom, "optionIf", path, null),
                Mark = DomFields.OptionalString(dom, "mark", path, null),
            };

            if (w.Kind == WidgetKind.Slider)
            {
                w.Min = DomFields.RequiredInt(dom, "min", path, -SliderLimit, SliderLimit);
                w.Max = DomFields.RequiredInt(dom, "max", path, -SliderLimit, SliderLimit);
                w.Step = DomFields.OptionalInt(dom, "step", path, 1, 1, SliderLimit);
                if (w.Max <= w.Min)
                {
                    throw new ContentFormatException(DomFields.Path(path, "max"), "max must be above min");
                }
            }
            else if (w.Kind == WidgetKind.ScrollView)
            {
                w.Min = DomFields.OptionalInt(dom, "min", path, 0, 0, 16384); // the content width (0 = the view's)
            }
            else if (w.Kind == WidgetKind.Pane)
            {
                w.Max = DomFields.OptionalInt(dom, "max", path, 0, 0, 16384); // grows up to it when there is room (0 = fixed)
            }

            BJObject row = DomFields.OptionalObject(dom, "rowTemplate", path);
            if (row != null)
            {
                w.RowTemplate = WidgetFromDom(row, DomFields.Path(path, "rowTemplate"), trust, depth + 1);
            }

            IReadOnlyList<WidgetDef> children = WidgetsFromDom(dom, "children", path, trust, depth + 1);
            w.Children = children.Count > 0 ? children : null;
            if (w.Kind == WidgetKind.SeatTable && (w.RowTemplate == null || w.RowTemplate.Children == null))
            {
                throw new ContentFormatException(DomFields.Path(path, "rowTemplate"), "a seat table needs a row template with children");
            }

            if (w.Kind == WidgetKind.SeatTable && w.Rows > MaxSeatRows)
            {
                throw new ContentFormatException(DomFields.Path(path, "rows"), "a seat table has at most " + MaxSeatRows + " rows");
            }

            bool needsBind = w.Kind == WidgetKind.MapPreview || w.Kind == WidgetKind.Chips || w.Kind == WidgetKind.CardList || w.Kind == WidgetKind.Detail
                || w.Kind == WidgetKind.Roll;
            if ((w.Kind == WidgetKind.IconToggleGrid && w.RowTemplate == null) || (needsBind && w.Bind == null))
            {
                throw new ContentFormatException(DomFields.Path(path, needsBind ? "bind" : "rowTemplate"), "missing");
            }

            if (w.Kind == WidgetKind.Table && (w.Columns == null || w.Columns.Length == 0))
            {
                throw new ContentFormatException(DomFields.Path(path, "columns"), "a table needs columns");
            }

            return w;
        }

        // An enum stored by name; fallback −1 = required.
        private static int Name(BJObject dom, string key, string path, string[] names, int fallback)
        {
            string value = DomFields.OptionalString(dom, key, path, null);
            if (value == null)
            {
                if (fallback < 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, key), "missing");
                }

                return fallback;
            }

            int i = Array.IndexOf(names, value);
            if (i < 0)
            {
                throw new ContentFormatException(DomFields.Path(path, key), "unknown \"" + value + "\" (expected " + string.Join(", ", names) + ")");
            }

            return i;
        }

        private static string[] Strings(BJObject dom, string key, string path)
        {
            BJArray array = DomFields.OptionalArray(dom, key, path);
            if (array == null)
            {
                return null;
            }

            var values = new string[array.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = DomFields.AsString(array[i], DomFields.Index(DomFields.Path(path, key), i));
            }

            return values;
        }

        private static void AddString(BJObject dom, string key, string value)
        {
            if (value != null)
            {
                dom.Add(key, value);
            }
        }

        private static void AddStrings(BJObject dom, string key, string[] values)
        {
            if (values == null)
            {
                return;
            }

            var array = new BJArray(values.Length);
            foreach (string v in values)
            {
                array.Add(v);
            }

            dom.Add(key, array);
        }
    }
}
