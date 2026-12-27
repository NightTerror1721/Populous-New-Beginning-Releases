using System;
using Populous.UI.Hud.Rendering;
using Populous.UI.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Info
{
    /// <summary>
    /// Every info popup as one mesh of the HUD atlas (plan F13.6): boxes, bars, icons and their shadows as quads in screen
    /// pixels from the rect's top-left, each carrying its popup's dissolve in uv1 for <c>Populous/UI/InfoPopup</c>.
    /// </summary>
    public sealed class ThingInfoGraphic : QuadBatchGraphic
    {
        private ThingInfoPresenter _presenter;
        private HudAtlas _atlas;
        private Vector4 _white;
        private Vector4 _dissolve;
        private float _scale = 1f;
        private int _ox;
        private int _oy;

        /// <summary>Draws what <paramref name="presenter"/> laid out with the sprites of <paramref name="atlas"/>.</summary>
        public void Use(ThingInfoPresenter presenter, HudAtlas atlas)
        {
            _presenter = presenter;
            _atlas = atlas;
            Atlas = atlas?.Texture;
            _white = atlas != null ? atlas.Uv(HudPieces.White) : Vector4.zero;
            SetVerticesDirty();
        }

        /// <inheritdoc/>
        protected override void Build(VertexHelper vh)
        {
            if (_presenter == null || _atlas == null)
            {
                return;
            }

            _scale = _presenter.Scale;
            for (int p = 0; p < ThingInfoPresenter.MaxPopups; p++)
            {
                if (!_presenter.TryGet(p, out ThingInfoFrame frame))
                {
                    continue;
                }

                _ox = frame.X;
                _oy = frame.Y;
                _dissolve = new Vector4(frame.Level, frame.Pattern, frame.X, frame.Y);
                for (int i = 0; i < frame.Count; i++)
                {
                    DrawPart(vh, in frame.Part(i));
                }
            }
        }

        private void DrawPart(VertexHelper vh, in ThingInfoPart part)
        {
            ThingInfoStyle style = _presenter.Style;
            int x = part.X;
            int y = part.Y;
            switch (part.Kind)
            {
                case ThingInfoPartKind.Box:
                    DrawBox(vh, x, y, part.W, part.H);
                    break;
                case ThingInfoPartKind.Highlight:
                    Fill(vh, x, y, part.W, part.H, style.BoxFill);
                    break;
                case ThingInfoPartKind.Icon:
                {
                    // A sprite smaller than its cell sits in its middle (the command icons).
                    Vector2Int size = _presenter.SizeOf(part.Sprite, 0);
                    if (size.x > 0 && (size.x < part.W || size.y < part.H))
                    {
                        x += Math.Max(0, (part.W - size.x) / 2);
                        y += Math.Max(0, (part.H - size.y) / 2);
                    }

                    if (part.Shadow)
                    {
                        Sprite(vh, x + 1, y + 1, part.Sprite, style.Shade); // One pixel right and down
                    }

                    if (part.DarkShadow)
                    {
                        Sprite(vh, x + 1, y + 1, part.Sprite, style.IconShadow);
                    }

                    Sprite(vh, x, y, part.Sprite, part.Greyed ? style.Greyed : (Color32)Color.white);
                    break;
                }

                case ThingInfoPartKind.Silhouette:
                    Sprite(vh, x, y, part.Sprite, style.Ghost);
                    break;
                case ThingInfoPartKind.Bar:
                {
                    // Each bar is a module of its own: translucent fill, light left and top, dark right and bottom; the value
                    // fills from the bottom, opaque.
                    DrawBox(vh, x, y, part.W, part.H);
                    int inner = part.H - 2;
                    int filled = part.Max > 0 ? (int)((long)part.Value * inner / part.Max) : 0;
                    Fill(vh, x + 1, y + 1 + inner - filled, part.W - 2, filled, BarColour(style, part.Tint));
                    break;
                }

                case ThingInfoPartKind.TrainingBar:
                {
                    DrawBox(vh, x, y, part.W, part.H);
                    int inner = part.W - 2;
                    int filled = part.Max > 0 ? (int)(Math.Min((long)part.Value, part.Max) * inner / part.Max) : 0;
                    Color32[] colours = style.TribeBars;
                    Color32 colour = colours != null && colours.Length > 0 ? colours[Math.Max(0, part.Tint - 1) % colours.Length] : style.Birth;
                    Fill(vh, x + 1, y + 1, filled, part.H - 2, colour);
                    break;
                }

                case ThingInfoPartKind.HealthBar:
                {
                    // A module like the others, the value over its top three inner rows, opaque.
                    DrawBox(vh, x, y, part.W, part.H);
                    int inner = part.W - 2;
                    int filled = part.Max > 0 ? (int)((long)part.Value * inner / part.Max) : 0;
                    int percent = part.Max > 0 ? (int)((long)part.Value * 100 / part.Max) : 0;
                    if (!(percent <= 25 && Blink(style)))
                    {
                        var tone = percent > 50 ? style.BuildingHealth : percent > 25 ? style.HealthHalf : style.Upgrade;
                        Fill(vh, x + 1, y + 1, filled, ThingInfoLayout.BuildingHealthRows, tone);
                    }

                    break;
                }
            }
        }

        private bool Blink(ThingInfoStyle style) => ((int)(_presenter.Clock / Math.Max(0.01f, style.BlinkSeconds)) & 1) != 0;

        private static Color32 BarColour(ThingInfoStyle style, int tint) =>
            tint == ThingInfoLayout.BirthTint ? style.Birth
            : tint == ThingInfoLayout.UpgradeTint || tint == ThingInfoLayout.WorshipTint ? style.Upgrade
            : style.Health;

        // A module: translucent fill, light left and top edges, dark right and bottom edges.
        private void DrawBox(VertexHelper vh, int x, int y, int w, int h)
        {
            ThingInfoStyle style = _presenter.Style;
            Fill(vh, x + 1, y + 1, w - 2, h - 2, style.BoxFill);
            Fill(vh, x, y, w, 1, style.BoxLight);
            Fill(vh, x, y + 1, 1, h - 1, style.BoxLight);
            Fill(vh, x + w - 1, y + 1, 1, h - 1, style.BoxDark);
            Fill(vh, x + 1, y + h - 1, w - 2, 1, style.BoxDark);
        }

        private void Fill(VertexHelper vh, int x, int y, int w, int h, Color32 colour)
        {
            if (w <= 0 || h <= 0)
            {
                return;
            }

            AddQuad(vh, Place(x, y, w, h), _white, colour, _dissolve);
        }

        // A sprite at its own size; a key the atlas lacks draws the brave (as the F9.16 view did).
        private void Sprite(VertexHelper vh, int x, int y, int key, Color32 tint)
        {
            string name = _presenter.SpriteName(key);
            if (!_atlas.Has(name))
            {
                name = _presenter.SpriteName((int)ThingInfoIcon.Brave);
                if (!_atlas.Has(name))
                {
                    return;
                }
            }

            Vector2 size = _atlas.SizeOf(name);
            AddQuad(vh, Place(x, y, size.x, size.y), _atlas.Uv(name), tint, _dissolve);
        }

        // Popup pixels → the graphic's pixels (screen pixels from its top-left).
        private Rect Place(float x, float y, float w, float h) =>
            new Rect(_ox + (x * _scale), _oy + (y * _scale), w * _scale, h * _scale);
    }
}
