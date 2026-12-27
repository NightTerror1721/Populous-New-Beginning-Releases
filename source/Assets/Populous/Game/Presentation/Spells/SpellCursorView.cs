using System;
using System.Collections.Generic;
using Populous.Assets;
using Populous.Data.Definitions;
using Populous.Simulation;
using UnityEngine;

namespace Populous.Presentation.Spells
{
    /// <summary>
    /// The cast-mode pointer: the golden spell pointer (POINT0-0 30 + game turn &amp; 3, hot spot at its top-left) and, off the
    /// panel, the spell's cursor icon (POINT0-0 38–57) with its top-left at (x, y − 16); when the cast is invalid the red "no"
    /// sign (hfx0-0 589) at (x + NoSignX, y − 16 + NoSignY) of the spell, and when only out of range also the walk icon
    /// (POINT0-0 80 + turn mod 4) at (x + 31, y − 16). Original pixels scaled with the screen. IMGUI: <see cref="Layout"/> each
    /// frame, <see cref="DrawGui"/> last in OnGUI. No allocation per frame.
    /// </summary>
    public sealed class SpellCursorView
    {
        /// <summary>Resources folder of the pointer sprites.</summary>
        public const string CursorResource = "Ui/Cursor";

        /// <summary>Resources folder of the "no" sign.</summary>
        public const string SpellsResource = "Ui/Spells";

        /// <summary>Pixels the icon sits above the hot spot.</summary>
        public const int IconRise = 16;

        /// <summary>Pixels right of the hot spot of the walk icon.</summary>
        public const int WalkOffset = 31;

        private readonly Texture2D[] _pointer = new Texture2D[4];
        private readonly Texture2D[] _walk = new Texture2D[4];
        private readonly IGameSprites _sprites;
        private readonly Texture2D _noSign;
        private readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();
        private Texture2D[] _bySpell = Array.Empty<Texture2D>();
        private object _definitions;
        private readonly Quad[] _quads = new Quad[4];
        private int _count;

        /// <summary>Loads the sprites (Populous &gt; Import &gt; Spell UI sprites).</summary>
        public SpellCursorView(IGameSprites sprites)
        {
            _sprites = sprites;
            for (int i = 0; i < 4; i++)
            {
                _pointer[i] = sprites.Texture(CursorResource + "/spell-pointer-0" + i);
                _walk[i] = sprites.Texture(CursorResource + "/walk-0" + i);
            }

            _noSign = sprites.Texture(SpellsResource + "/no-sign");
        }

        /// <summary>True when the pointer sprites were found.</summary>
        public bool HasSprites => _pointer[0] != null;

        /// <summary>
        /// Lays the pointer out at <paramref name="pointer"/> (screen pixels, y up) for <paramref name="spell"/> with
        /// <paramref name="look"/>, its sprites scaled by <paramref name="scale"/>.
        /// </summary>
        public void Layout(IWorldView world, int spell, SpellCursorLook look, Vector2 pointer, float scale)
        {
            _count = 0;
            if (world == null || !HasSprites)
            {
                return;
            }

            Bind(world);
            long turn = world.Tick / Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            float x = Mathf.Round(pointer.x);
            float y = Mathf.Round(Screen.height - pointer.y); // GUI y goes down
            if (look != SpellCursorLook.Pointer && (uint)spell < (uint)_bySpell.Length)
            {
                float iconY = y - (IconRise * scale);
                Add(_bySpell[spell], x, iconY, scale);
                if (look == SpellCursorLook.Invalid || look == SpellCursorLook.OutOfRange)
                {
                    SpellDefinition definition = world.Definitions.Source.Spells[spell];
                    Add(_noSign, x + (definition.NoSignX * scale), iconY + (definition.NoSignY * scale), scale);
                }

                if (look == SpellCursorLook.OutOfRange)
                {
                    Add(_walk[(int)(turn & 3)], x + (WalkOffset * scale), iconY, scale);
                }
            }

            Add(_pointer[(int)(turn & 3)], x, y, scale);
        }

        /// <summary>Forgets the layout (nothing drawn).</summary>
        public void Hide() => _count = 0;

        /// <summary>Draws the last layout (call last in OnGUI; the repaint event only).</summary>
        public void DrawGui()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            for (int i = 0; i < _count; i++)
            {
                GUI.DrawTexture(_quads[i].Rect, _quads[i].Texture);
            }
        }

        private void Bind(IWorldView world)
        {
            if (ReferenceEquals(_definitions, world.Definitions.Source))
            {
                return;
            }

            _definitions = world.Definitions.Source;
            IReadOnlyList<SpellDefinition> spells = world.Definitions.Source.Spells;
            _bySpell = new Texture2D[spells.Count];
            for (int i = 0; i < spells.Count; i++)
            {
                string name = string.IsNullOrEmpty(spells[i].Cursor) ? spells[i].Id : spells[i].Cursor;
                if (!_icons.TryGetValue(name, out Texture2D icon))
                {
                    icon = _sprites.Texture(CursorResource + "/cursor-" + name);
                    _icons[name] = icon;
                }

                _bySpell[i] = icon;
            }
        }

        private void Add(Texture2D texture, float left, float top, float scale)
        {
            if (texture != null && _count < _quads.Length)
            {
                _quads[_count++] = new Quad { Texture = texture, Rect = new Rect(left, top, texture.width * scale, texture.height * scale) };
            }
        }

        private struct Quad
        {
            public Texture2D Texture;
            public Rect Rect;
        }
    }
}
