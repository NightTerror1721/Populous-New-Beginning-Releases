using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>One of a list of values (◀ ▶); a dropdown shows them all on a press.</summary>
    public sealed class SelectorView : FormRowView
    {
        private readonly List<string> _options = new List<string>();
        private WidgetKind _kind = WidgetKind.Selector;

        /// <inheritdoc/>
        public override WidgetKind Kind => _kind;

        /// <summary>True while a dropdown's list is open.</summary>
        public bool Open { get; private set; }

        /// <summary>The option the open list highlights.</summary>
        public int OpenFocus { get; set; }

        /// <summary>Sets the pool kind (selector or dropdown).</summary>
        public void As(WidgetKind kind) => _kind = kind;

        /// <summary>The value's rect (the open list hangs from it).</summary>
        public Rect ValueRect => ControlRect;

        /// <summary>The options (loaded).</summary>
        public IReadOnlyList<string> Options
        {
            get
            {
                Load();
                return _options;
            }
        }

        /// <summary>The options.</summary>
        public int OptionCount
        {
            get
            {
                Load();
                return _options.Count;
            }
        }

        /// <inheritdoc/>
        public override void Detach()
        {
            Close();
            _conditions.Clear(); // a pooled picker gets another def (another optionIf)
            _conditionFor.Clear();
            _hintKey = null;
            base.Detach();
        }

        /// <summary>Picks option <paramref name="i"/> and closes the list.</summary>
        public void Choose(int i)
        {
            Load();
            if (i >= 0 && i < _options.Count && !OptionEnabled(i))
            {
                return; // greyed (taken): the list stays open
            }

            if (i >= 0 && i < _options.Count)
            {
                Env.Binding.SetChoice(Def.Bind, _options[i]);
            }

            Close();
        }

        /// <summary>Closes the list.</summary>
        public void Close()
        {
            Open = false;
            if (Env != null && Env.OpenList == this)
            {
                Env.OpenList = null;
            }
        }

        private void OpenList()
        {
            Open = _options.Count > 0;
            OpenFocus = Math.Max(0, Index());
            if (Open)
            {
                Env.OpenList?.Close();
                Env.OpenList = this;
            }
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            if (!Enabled)
            {
                return true;
            }

            Load();
            if (Open)
            {
                Close(); // the screen takes presses on the open list
                return true;
            }

            if (DropsList)
            {
                OpenList();
                return true;
            }

            Step(at.x < ControlRect.center.x ? -1 : 1);
            return true;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (!Enabled)
            {
                return false;
            }

            Load();
            if (Open)
            {
                switch (key)
                {
                    case MenuKey.Up:
                        OpenFocus = Math.Max(0, OpenFocus - 1);
                        return true;
                    case MenuKey.Down:
                        OpenFocus = Math.Min(_options.Count - 1, OpenFocus + 1);
                        return true;
                    case MenuKey.Accept:
                        Choose(OpenFocus);
                        return true;
                    case MenuKey.Back:
                        Close();
                        return true;
                }

                return true;
            }

            if (key == MenuKey.Left || key == MenuKey.Right)
            {
                Step(key == MenuKey.Left ? -1 : 1);
                return true;
            }

            if (key == MenuKey.Accept && DropsList)
            {
                OpenList();
                return true;
            }

            return false;
        }

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            base.Refresh(focused);
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused)
        {
            DrawField(g, focused);
            uint? rgb = _kind == WidgetKind.SwatchPicker ? Env.Binding.SwatchOf(Def.Bind, Env.Binding.GetChoice(Def.Bind)) : null;
            if (rgb.HasValue)
            {
                Rect r = ControlRect;
                float side = Mathf.Min(r.height - 10f, r.width - 10f);
                var chip = new Rect(r.center.x - (side * 0.5f), r.center.y - (side * 0.5f), side, side);
                g.Fill(chip, Rgb(rgb.Value, (byte)(Enabled ? 255 : 110)));
                ScrollViewWidget.Outline(g, chip, new Color32(0, 0, 0, 160), 2f);
            }

            MenuImage? image = Env.Binding.ImageOf(Def.Bind, Env.Binding.GetChoice(Def.Bind));
            if (image.HasValue)
            {
                Rect r = ControlRect;
                DrawImage(g, image.Value, new Rect(r.x + 2f, r.y + 1f, r.width - 4f, r.height - 2f), (byte)(Enabled ? 255 : 110));
            }
        }

        /// <summary>
        /// Draws <paramref name="image"/> as large as fits in <paramref name="box"/> (aspect kept, whole pixels of the art when it
        /// can), centred; its tint sprite over it in the tint colour.
        /// </summary>
        internal static void DrawImage(MenuGraphic g, MenuImage image, Rect box, byte alpha)
        {
            if (image.Sprite == null || !g.Has(image.Sprite))
            {
                return;
            }

            Vector2 size = g.SizeOf(image.Sprite);
            if (size.x <= 0f || size.y <= 0f)
            {
                return;
            }

            float k = Mathf.Min(box.width / size.x, box.height / size.y);
            var r = new Rect(Mathf.Round(box.center.x - (size.x * k * 0.5f)), Mathf.Round(box.center.y - (size.y * k * 0.5f)), Mathf.Round(size.x * k), Mathf.Round(size.y * k));
            g.Sprite(image.Sprite, r, new Color32(255, 255, 255, alpha));
            if (image.Tint != null && g.Has(image.Tint))
            {
                g.Sprite(image.Tint, r, Rgb(image.TintRgb, alpha));
            }
        }

        /// <summary>Option <paramref name="i"/>'s picture, or null.</summary>
        public MenuImage? OptionImage(int i)
        {
            Load();
            return i >= 0 && i < _options.Count ? Env.Binding.ImageOf(Def.Bind, _options[i]) : null;
        }

        /// <summary>Who holds option <paramref name="i"/> (shown by a taken option), or null.</summary>
        public MenuTag? OptionTag(int i)
        {
            Load();
            return i >= 0 && i < _options.Count ? Env.Binding.TagOf(Def.Bind, _options[i]) : null;
        }

        /// <summary>True when the options have pictures (the open list draws them, in taller rows).</summary>
        public bool HasImages => Env.Binding.HasImages(Def.Bind);

        /// <summary>True when option <paramref name="i"/> can be picked (a swatch picker greys the ones its condition refuses).</summary>
        public bool OptionEnabled(int i)
        {
            Load();
            if (i < 0 || i >= _options.Count || string.IsNullOrEmpty(Def.OptionIf))
            {
                return true;
            }

            while (_conditions.Count <= i)
            {
                _conditions.Add(null);
                _conditionFor.Add(null);
            }

            if (!ReferenceEquals(_conditionFor[i], _options[i]))
            {
                _conditionFor[i] = _options[i]; // the condition string is made once per option value, not per frame
                _conditions[i] = Def.OptionIf.Replace("{value}", _options[i]);
            }

            return Env.Actions.Holds(_conditions[i]);
        }

        private readonly List<string> _conditions = new List<string>(), _conditionFor = new List<string>();

        /// <summary>Option <paramref name="i"/>'s colour chip (0xRRGGBB), or null.</summary>
        public uint? OptionSwatch(int i)
        {
            Load();
            return i >= 0 && i < _options.Count ? Env.Binding.SwatchOf(Def.Bind, _options[i]) : null;
        }

        /// <summary>0xRRGGBB as a colour.</summary>
        internal static Color32 Rgb(uint rgb, byte alpha = 255) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, alpha);

        private bool DropsList => _kind == WidgetKind.Dropdown || _kind == WidgetKind.SwatchPicker;

        /// <inheritdoc/>
        public override string HintAt(Vector2 at) => HintOf(Env.Binding.GetChoice(Def.Bind)) ?? base.HintAt(at);

        /// <summary>The key of option <paramref name="i"/>'s explanation, or null.</summary>
        public string OptionHint(int i)
        {
            Load();
            return i >= 0 && i < _options.Count ? HintOf(_options[i]) : null;
        }

        private string HintOf(string value)
        {
            if (value == null)
            {
                return null;
            }

            if (_hintKey == null || !ReferenceEquals(value, _hintValue))
            {
                _hintValue = value; // the key is made once per value, not per frame
                _hintKey = (Def.Id ?? Def.Label ?? Def.Bind) + "." + value;
            }

            return Env.Look.HintOf(_hintKey);
        }

        private string _hintValue, _hintKey;

        /// <summary>The label of option <paramref name="value"/>: key <c>id.value</c> (else <c>label.value</c>) when the table has it, else the value.</summary>
        public string OptionText(string value)
        {
            if (Def.Id != null && Env.Look.Has(Def.Id + "." + value))
            {
                return Env.Look.Get(Def.Id + "." + value);
            }

            string key = (Def.Label ?? Def.Bind) + "." + value;
            return Env.Look.Has(key) ? Env.Look.Get(key) : value;
        }

        /// <inheritdoc/>
        protected override string ValueText()
        {
            string value = Env.Binding.GetChoice(Def.Bind) ?? string.Empty;
            if (_kind == WidgetKind.SwatchPicker && Env.Binding.SwatchOf(Def.Bind, value).HasValue)
            {
                return string.Empty; // the chip says it
            }

            if (Env.Binding.ImageOf(Def.Bind, value).HasValue)
            {
                return string.Empty; // the picture says it
            }

            return (DropsList ? string.Empty : "< ") + OptionText(value) + (DropsList ? " ▼" : " >");
        }

        private int Index() => _options.IndexOf(Env.Binding.GetChoice(Def.Bind));

        private void Step(int d)
        {
            Load();
            if (_options.Count == 0)
            {
                return;
            }

            int i = Index();
            i = ((i < 0 ? 0 : i + d) % _options.Count + _options.Count) % _options.Count;
            Env.Binding.SetChoice(Def.Bind, _options[i]);
        }

        private void Load()
        {
            _options.Clear();
            if (Def.Options != null)
            {
                _options.AddRange(Def.Options);
                return;
            }

            IReadOnlyList<string> bound = Env.Binding.OptionsOf(Def.Bind);
            if (bound != null)
            {
                for (int i = 0; i < bound.Count; i++)
                {
                    _options.Add(bound[i]);
                }
            }
        }
    }
}
