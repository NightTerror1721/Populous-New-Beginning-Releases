using System.Text;
using Populous.Data.Ui;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// A typed number (<c>numberInput</c>, a skirmish seed): a press or Enter starts editing its text; digits add, Backspace
    /// removes, Enter or a press elsewhere writes it through the binding's text setter (which may refuse it), Esc drops it.
    /// </summary>
    public sealed class NumberInputView : FormRowView
    {
        /// <summary>The most digits (a ulong has 20).</summary>
        public const int MaxDigits = 20;

        private readonly StringBuilder _buffer = new StringBuilder(MaxDigits);
        private string _shown; // the typed text with its caret, made once per change
        private WidgetKind _kind = WidgetKind.NumberInput;

        /// <summary>The most characters a text field (<c>textInput</c>, a preset's name) takes.</summary>
        public const int MaxText = 64;

        /// <inheritdoc/>
        public override WidgetKind Kind => _kind;

        /// <summary>Sets the pool kind: digits only (numberInput) or any text (textInput).</summary>
        public void As(WidgetKind kind) => _kind = kind;

        private bool AnyText => _kind == WidgetKind.TextInput;

        private int MaxLength => AnyText ? MaxText : MaxDigits;

        /// <summary>True while its text is being typed.</summary>
        public bool Editing => Env != null && Env.Editing == this;

        /// <inheritdoc/>
        public override void Detach()
        {
            if (Editing)
            {
                Env.Editing = null; // the screen goes: what was typed is dropped
            }

            _shown = null;
            base.Detach();
        }

        /// <inheritdoc/>
        public override bool Press(Vector2 at)
        {
            if (Enabled)
            {
                Begin();
            }

            return true;
        }

        /// <inheritdoc/>
        public override bool Key(MenuKey key)
        {
            if (!Editing)
            {
                if (key != MenuKey.Accept || !Enabled)
                {
                    return false;
                }

                Begin();
                return true;
            }

            switch (key)
            {
                case MenuKey.Accept:
                    Commit();
                    return true;
                case MenuKey.Back:
                    Cancel();
                    return true;
                default:
                    Commit(); // moving on keeps what was typed
                    return false;
            }
        }

        /// <summary>A typed character: a digit adds, <c>'\b'</c> removes the last; false when it is not taken.</summary>
        public bool Type(char c)
        {
            if (!Editing)
            {
                return false;
            }

            if (c == '\b')
            {
                if (_buffer.Length > 0)
                {
                    _buffer.Length--;
                }
            }
            else if ((AnyText ? !char.IsControl(c) : c >= '0' && c <= '9') && _buffer.Length < MaxLength)
            {
                _buffer.Append(c);
            }
            else
            {
                return false;
            }

            _shown = null;
            return true;
        }

        /// <summary>Writes the typed text through the binding and stops editing.</summary>
        public void Commit()
        {
            if (!Editing)
            {
                return;
            }

            Env.Editing = null;
            _shown = null;
            if (_buffer.Length > 0)
            {
                Env.Binding.SetText(Def.Bind, _buffer.ToString());
            }
        }

        /// <summary>Stops editing, keeping the bound value.</summary>
        public void Cancel()
        {
            if (Editing)
            {
                Env.Editing = null;
                _shown = null;
            }
        }

        /// <inheritdoc/>
        public override void Draw(MenuGraphic g, bool focused) => DrawField(g, focused || Editing, AnyText);

        /// <summary>True when it shows its placeholder (<c>tooltip</c>): empty, not being typed.</summary>
        public bool ShowsPlaceholder => !Editing && !string.IsNullOrEmpty(Def?.Tooltip) && string.IsNullOrEmpty(Env.Binding.GetText(Def.Bind));

        /// <inheritdoc/>
        public override void Refresh(bool focused)
        {
            base.Refresh(focused);
            if (ShowsPlaceholder)
            {
                Value.alpha = 0.45f; // a hint of what to type (the Load screen's search)
            }
        }

        /// <inheritdoc/>
        protected override string ValueText()
        {
            if (Editing)
            {
                if (_shown == null)
                {
                    _shown = _buffer.Append('_').ToString();
                    _buffer.Length--;
                }

                return _shown;
            }

            if (ShowsPlaceholder)
            {
                return TextOf(Def.Tooltip);
            }

            return Env.Binding.GetText(Def.Bind) ?? string.Empty; // a seed changes by actions too (a new one), not only writes
        }

        private void Begin()
        {
            if (Editing)
            {
                return;
            }

            Env.Editing?.Commit();
            Env.OpenList?.Close();
            Env.Editing = this;
            _buffer.Clear();
            _buffer.Append(Env.Binding.GetText(Def.Bind));
            if (_buffer.Length > MaxLength)
            {
                _buffer.Length = MaxLength;
            }

            _shown = null;
        }
    }
}
