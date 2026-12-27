using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Ui;
using Populous.Simulation.Messages;
using Populous.UI.Hud;
using Populous.UI.Hud.Rendering;
using Populous.UI.Text;
using Populous.UI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Populous.UI.Messages
{
    /// <summary>The whole stack in one mesh: frames, tribe fills, sprites and place markers.</summary>
    public sealed class MessageStackGraphic : NineQuadGraphic
    {
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static readonly Color32 Dim = new Color32(215, 215, 215, 255);

        /// <summary>The presenter drawn.</summary>
        public MessagePresenter Presenter { get; set; }

        /// <summary>True when the atlas has <paramref name="name"/>.</summary>
        public bool HasSprite(string name) => HudAtlas != null && HudAtlas.Has(name);

        /// <inheritdoc/>
        protected override void Build(VertexHelper vh)
        {
            MessageQueue queue = Presenter?.Queue;
            if (queue == null || HudAtlas == null)
            {
                return;
            }

            MessageStack stack = Presenter.Stack;
            float height = rectTransform.rect.height;
            for (int i = 0; i < stack.Count; i++)
            {
                ref readonly MessageStack.Icon icon = ref stack[i];
                int q = queue.IndexOf(icon.Serial);
                if (q < 0)
                {
                    continue;
                }

                Message m = queue[q];
                MessageKindDef def = queue.Kinds[m.Kind];
                bool lit = Presenter.IsHighlighted(m.Serial);
                // y down from the rect's top.
                var r = new Rect(0f, height - icon.Bottom - icon.Height, MessageStack.Width, icon.Height);
                // the frame, then — only for a message of a tribe — its colour as a bar along the bottom, then the sprite.
                AddNine(vh, lit ? HudPieces.SmallFrameHover : HudPieces.SmallFrame, r, White);
                if (Presenter.TryBarColour(m, out Color32 bar))
                {
                    AddFill(vh, MessagePresenter.TribeBar(r), bar);
                }
                string sprite = Presenter.SpriteOf(m, def);
                if (sprite != null && HudAtlas.Has(sprite))
                {
                    Vector2 size = HudAtlas.SizeOf(sprite);
                    float k = Mathf.Min(1f, Mathf.Min((r.width - 4f) / Mathf.Max(1f, size.x), (r.height - 4f) / Mathf.Max(1f, size.y)));
                    float w = Mathf.Round(size.x * k), h = Mathf.Round(size.y * k);
                    Color32 tint = lit ? White : Dim;
                    AddSprite(vh, sprite, new Rect(r.x + Mathf.Floor((r.width - w) / 2f), r.y + Mathf.Floor((r.height - h) / 2f), w, h), tint);
                }

                if (m.HasLocation && HudAtlas.Has(MarkerSprite))
                {
                    Vector2 size = HudAtlas.SizeOf(MarkerSprite);
                    AddSprite(vh, MarkerSprite, new Rect(r.xMax - size.x, r.y, size.x, size.y), White);
                }
            }
        }

        /// <summary>The place marker (177).</summary>
        public const string MarkerSprite = "message-location";
    }
}
