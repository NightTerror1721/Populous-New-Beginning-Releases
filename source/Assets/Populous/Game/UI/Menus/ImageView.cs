using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>A sprite of the atlas, at its size (centred).</summary>
    public sealed class ImageView : WidgetView
    {
        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Image;

        /// <inheritdoc/>
        public override bool Focusable => false;

        /// <inheritdoc/>
        public override float Measure(float width) => Env.Look.Atlas != null ? Env.Look.Atlas.SizeOf(Def.Image).y + 4f : 0f;

        /// <inheritdoc/>
        public override void Detach()
        {
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            Vector2 size = g.SizeOf(Def.Image);
            g.Sprite(Def.Image, new Rect(Rect.center.x - (size.x * 0.5f), Rect.y + 2f, size.x, size.y), new Color32(255, 255, 255, 255));
        }

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
        }
    }
}
