using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>On / off.</summary>
    public sealed class ToggleView : FormRowView
    {
        /// <inheritdoc/>
        public override WidgetKind Kind => WidgetKind.Toggle;

        private bool On => Env.Binding.GetInt(Def.Bind) != 0;

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            Flip();
            return true;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (!Enabled || (key != MenuKey.Accept && key != MenuKey.Left && key != MenuKey.Right))
            {
                return false;
            }

            Flip();
            return true;
        }

        /// <inheritdoc/>
        protected override string ValueText() => "< " + Env.Look.Get(On ? "ui.on" : "ui.off") + " >";

        private void Flip()
        {
            if (Enabled)
            {
                Env.Binding.SetInt(Def.Bind, On ? 0 : 1);
            }
        }
    }
}
