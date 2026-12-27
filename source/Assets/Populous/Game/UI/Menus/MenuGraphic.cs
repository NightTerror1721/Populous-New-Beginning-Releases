using System.Collections.Generic;
using Populous.UI.Hud.Rendering;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Menus
{
    /// <summary>
    /// Every frame, slab, track, knob, bar and fill of a screen in one mesh (D20 (3)): widgets add commands each layout and
    /// the mesh is rebuilt only when they change. Coordinates are virtual px from the graphic's top-left, y down.
    /// </summary>
    public sealed class MenuGraphic : NineQuadGraphic
    {
        private readonly List<Command> _commands = new List<Command>(64);

        /// <summary>Commands this build.</summary>
        public int CommandCount => _commands.Count;

        /// <summary>Clears the commands (call before a new layout).</summary>
        public void Clear()
        {
            _commands.Clear();
            SetVerticesDirty();
        }

        /// <summary>A 9-slice <paramref name="prefix"/> over <paramref name="rect"/>.</summary>
        public void Nine(string prefix, Rect rect, Color32 tint, float scale = 1f) => Add(new Command(0, prefix, rect, tint, scale));

        /// <summary>Sprite <paramref name="name"/> stretched over <paramref name="rect"/>.</summary>
        public void Sprite(string name, Rect rect, Color32 tint) => Add(new Command(1, name, rect, tint, 1f));

        /// <summary>A flat fill over <paramref name="rect"/>.</summary>
        public void Fill(Rect rect, Color32 tint) => Add(new Command(2, null, rect, tint, 1f));

        /// <summary>The 16 × 16 message slab tiles (1450–1465) over <paramref name="rect"/> (whole tiles).</summary>
        public void Slab(Rect rect, Color32 tint) => Add(new Command(3, null, rect, tint, 1f));

        /// <summary>The front-end <c>feboxes</c> tiles over <paramref name="rect"/>.</summary>
        public void FeBoxes(Rect rect, Color32 tint) => Add(new Command(4, null, rect, tint, 1f));

        /// <summary>A box of <paramref name="tiles"/> over <paramref name="rect"/>.</summary>
        public void Box(Data.Ui.BoxTiles tiles, Rect rect, Color32 tint)
        {
            if (tiles == Data.Ui.BoxTiles.FeBoxes)
            {
                FeBoxes(rect, tint);
            }
            else if (tiles == Data.Ui.BoxTiles.Slab)
            {
                Slab(rect, tint);
            }
        }

        /// <summary>
        /// The <c>feboxes</c> tile at (<paramref name="c"/>, <paramref name="r"/>) of a <paramref name="cols"/> ×
        /// <paramref name="rows"/> box: 1 TL, 4 TR, 6 BL, 9 BR; top 3 / 2 and bottom 8 / 7 by column parity; left 10, right 5,
        /// inside 0.
        /// </summary>
        public static string FeBoxTile(int c, int r, int cols, int rows)
        {
            bool top = r == 0, bottom = r == rows - 1, left = c == 0, right = c == cols - 1;
            int k;
            if (left)
            {
                k = top ? 1 : bottom ? 6 : 10;
            }
            else if (right)
            {
                k = top ? 4 : bottom ? 9 : 5;
            }
            else if (top)
            {
                k = (c & 1) == 0 ? 3 : 2;
            }
            else if (bottom)
            {
                k = (c & 1) == 0 ? 8 : 7;
            }
            else
            {
                k = 0;
            }

            return FeBoxNames[k];
        }

        private static readonly string[] FeBoxNames =
        {
            "fe-box-0", "fe-box-1", "fe-box-2", "fe-box-3", "fe-box-4", "fe-box-5", "fe-box-6", "fe-box-7", "fe-box-8", "fe-box-9", "fe-box-10",
        };

        /// <summary>The atlas's size of <paramref name="name"/>, virtual px.</summary>
        public Vector2 SizeOf(string name) => HudAtlas != null ? HudAtlas.SizeOf(name) : Vector2.zero;

        /// <summary>True when the atlas has <paramref name="name"/>.</summary>
        public bool Has(string name) => HudAtlas != null && HudAtlas.Has(name);

        /// <summary>The 9-slice slab piece at tile (<paramref name="c"/>, <paramref name="r"/>) of a <paramref name="cols"/> × <paramref name="rows"/> slab.</summary>
        public static string SlabTile(int c, int r, int cols, int rows)
        {
            bool top = r == 0, bottom = r == rows - 1, left = c == 0, right = c == cols - 1;
            if (top)
            {
                return left ? "message-box-tl" : right ? "message-box-tr" : (c & 1) == 0 ? "message-box-top-0" : "message-box-top-1";
            }

            if (bottom)
            {
                return left ? "message-box-bl" : right ? "message-box-br" : (c & 1) == 0 ? "message-box-bottom-0" : "message-box-bottom-1";
            }

            if (left)
            {
                return (r & 1) == 0 ? "message-box-left-0" : "message-box-left-1";
            }

            if (right)
            {
                return (r & 1) == 0 ? "message-box-right-0" : "message-box-right-1";
            }

            return FillNames[(r & 1) + (2 * (c & 1))];
        }

        private static readonly string[] FillNames = { "message-box-fill-0", "message-box-fill-1", "message-box-fill-2", "message-box-fill-3" };

        /// <inheritdoc/>
        protected override void Build(VertexHelper vh)
        {
            foreach (Command c in _commands)
            {
                switch (c.Kind)
                {
                    case 0:
                        AddNine(vh, c.Name, c.Rect, c.Tint, c.Scale);
                        break;
                    case 1:
                        AddSprite(vh, c.Name, c.Rect, c.Tint);
                        break;
                    case 2:
                        AddFill(vh, c.Rect, c.Tint);
                        break;
                    case 3:
                        AddTiles(vh, c.Rect, c.Tint, false);
                        break;
                    default:
                        AddTiles(vh, c.Rect, c.Tint, true);
                        break;
                }
            }
        }

        // Whole 16 px tiles (the original's boxes are tile counts), stretched a little to cover the rect exactly.
        private void AddTiles(VertexHelper vh, Rect rect, Color32 tint, bool fe)
        {
            const float Tile = 16f;
            int cols = Mathf.Max(2, Mathf.RoundToInt(rect.width / Tile)), rows = Mathf.Max(2, Mathf.RoundToInt(rect.height / Tile));
            float w = rect.width / cols, h = rect.height / rows;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    string name = fe ? FeBoxTile(c, r, cols, rows) : SlabTile(c, r, cols, rows);
                    AddSprite(vh, name, new Rect(rect.x + (c * w), rect.y + (r * h), w, h), tint);
                }
            }
        }

        private void Add(Command c)
        {
            _commands.Add(c);
            SetVerticesDirty();
        }

        private readonly struct Command
        {
            public Command(int kind, string name, Rect rect, Color32 tint, float scale)
            {
                Kind = kind;
                Name = name;
                Rect = rect;
                Tint = tint;
                Scale = scale;
            }

            public int Kind { get; }

            public string Name { get; }

            public Rect Rect { get; }

            public Color32 Tint { get; }

            public float Scale { get; }
        }
    }
}
