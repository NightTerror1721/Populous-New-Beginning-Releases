using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>A line between groups.</summary>
    public sealed class SeparatorView : WidgetView
    {
        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Separator;

        /// <inheritdoc/>
        public override bool Focusable => false;

        /// <inheritdoc/>
        public override float Measure(float width) => 10f;

        /// <inheritdoc/>
        public override void Detach()
        {
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused) =>
            g.Nine(ScrollBarLook.Bevel, new Rect(Rect.x + 12f, Rect.center.y - 2f, Rect.width - 24f, 4f), new Color32(255, 255, 255, 220)); // feboxes' raised bevel as a ridge

        /// <inheritdoc/>
        protected override void OnAttach(RectTransform parent)
        {
        }
    }
}
