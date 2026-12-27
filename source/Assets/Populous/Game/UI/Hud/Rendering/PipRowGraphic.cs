using System;
using Populous.UI.Spells;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Hud.Rendering
{
    /// <summary>
    /// All shot pips of one slot in one mesh (plan F13 D20 (3), Q18): up to 10, laid out by <see cref="PipRowLayout"/>, each
    /// drawn with the sprite of its <see cref="SpellPipKind"/>. <see cref="SetPips"/> rebuilds the mesh only when a kind or
    /// the count changed. No allocation.
    /// </summary>
    public sealed class PipRowGraphic : QuadBatchGraphic
    {
        private const int KindCount = 6;

        private readonly SpellPipKind[] _kinds = new SpellPipKind[PipRowLayout.MaxPips];
        private readonly Rect[] _rects = new Rect[PipRowLayout.MaxPips];
        private readonly Vector4[] _uvs = new Vector4[KindCount];
        private int _count;
        private Vector2Int _slotSize = new Vector2Int(31, 43);

        /// <summary>Pips shown.</summary>
        public int Count => _count;

        /// <summary>Takes the pip sprites (<paramref name="names"/>, in <see cref="SpellPipKind"/> order) from <paramref name="atlas"/>.</summary>
        public void SetAtlas(HudAtlas atlas, ReadOnlySpan<string> names)
        {
            for (int k = 0; k < KindCount; k++)
            {
                _uvs[k] = atlas != null && k < names.Length ? atlas.Uv(names[k]) : Vector4.zero;
            }

            Atlas = atlas?.Texture;
            SetVerticesDirty();
        }

        /// <summary>The slot's size in virtual pixels (the layout depends on it).</summary>
        public void SetSlotSize(int width, int height)
        {
            if (_slotSize.x == width && _slotSize.y == height)
            {
                return;
            }

            _slotSize = new Vector2Int(width, height);
            SetVerticesDirty();
        }

        /// <summary>Shows <paramref name="kinds"/> (at most 10; an empty span hides the row); true when the mesh changes.</summary>
        public bool SetPips(ReadOnlySpan<SpellPipKind> kinds)
        {
            int count = Math.Min(kinds.Length, PipRowLayout.MaxPips);
            bool changed = count != _count;
            for (int k = 0; k < count; k++)
            {
                changed |= _kinds[k] != kinds[k];
                _kinds[k] = kinds[k];
            }

            _count = count;
            if (changed)
            {
                SetVerticesDirty();
            }

            return changed;
        }

        /// <inheritdoc/>
        protected override void Build(VertexHelper vh)
        {
            int n = PipRowLayout.Layout(_count, _slotSize.x, _slotSize.y, _rects);
            for (int k = 0; k < n; k++)
            {
                AddQuad(vh, _rects[k], _uvs[(int)_kinds[k]], color);
            }
        }
    }
}
