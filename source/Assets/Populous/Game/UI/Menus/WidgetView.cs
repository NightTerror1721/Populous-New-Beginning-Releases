using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// One widget on screen (plan F13.9a): measures, places its labels, adds its frames to the screen's
    /// <see cref="MenuGraphic"/>, and takes pointer and key input. Coordinates are virtual px in the screen's frame, y down.
    /// Pooled by kind (<see cref="WidgetFactory"/>).
    /// </summary>
    public abstract class WidgetView
    {
        /// <summary>Row height of form rows.</summary>
        public const float RowHeight = 24f;

        /// <summary>The definition.</summary>
        public WidgetDef Def { get; private set; }

        /// <summary>Where it is.</summary>
        public Rect Rect { get; protected set; }

        /// <summary>False when its <c>enabledIf</c> fails.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>True when it takes keyboard focus.</summary>
        public virtual bool Focusable => Enabled;

        /// <summary>Its kind (the pool's key).</summary>
        public abstract WidgetKind Kind { get; }

        /// <summary>The environment.</summary>
        protected WidgetEnv Env { get; private set; }

        /// <summary>Attaches to <paramref name="def"/> under <paramref name="parent"/>.</summary>
        public void Attach(WidgetDef def, WidgetEnv env, RectTransform parent)
        {
            Def = def;
            Env = env;
            OnAttach(parent);
        }

        /// <summary>Releases its labels (back to the pool).</summary>
        public abstract void Detach();

        /// <summary>Gets its labels under <paramref name="parent"/>.</summary>
        protected abstract void OnAttach(RectTransform parent);

        /// <summary>Height it needs at <paramref name="width"/>.</summary>
        public virtual float Measure(float width) => RowHeight;

        /// <summary>
        /// The least height it gives up to when its column overflows (a widget that scrolls itself: a list), or −1 when it
        /// keeps what it measures.
        /// </summary>
        public virtual float MinHeight => -1f;

        /// <summary>Places it at <paramref name="rect"/>.</summary>
        public virtual void Place(Rect rect) => Rect = rect;

        /// <summary>Adds its frames.</summary>
        public virtual void Draw(MenuGraphic g, bool focused)
        {
        }

        /// <summary>Updates its labels (values, focus, language).</summary>
        public virtual void Refresh(bool focused)
        {
        }

        /// <summary>A press at <paramref name="at"/> (inside <see cref="Rect"/>); true when it took it.</summary>
        public virtual bool Press(Vector2 at) => false;

        /// <summary>The pointer moved while pressed.</summary>
        public virtual void Drag(Vector2 at)
        {
        }

        /// <summary>The press ended.</summary>
        public virtual void Release()
        {
        }

        /// <summary>A key while focused; true when it took it.</summary>
        public virtual bool Key(MenuKey key) => false;

        /// <summary>A wheel over it; true when it scrolled.</summary>
        public virtual bool Wheel(float notches, bool shift) => false;

        /// <summary>Real-time step (smooth scrolling).</summary>
        public virtual bool Tick(float seconds) => false;

        /// <summary>True when <paramref name="view"/> is this widget or one placed in its frame (popups anchor through it).</summary>
        public virtual bool Holds(WidgetView view) => view == this;

        /// <summary>True when the height it measures changed since it was placed (rows shown or hidden): its column lays out again.</summary>
        public virtual bool SizeChanged => false;

        /// <summary>Gets a label from the pool.</summary>
        protected TextMeshProUGUI Label(RectTransform parent, MenuTextRole role, float size)
        {
            TextMeshProUGUI label = Env.Texts.Get(parent);
            Env.Look.Style(label, role, size);
            return label;
        }

        /// <summary>Returns a label.</summary>
        protected void Free(ref TextMeshProUGUI label)
        {
            Env?.Texts.Return(label);
            label = null;
        }

        /// <summary>Sets a label's text only when it changed (no rebuild otherwise).</summary>
        protected static void SetText(TextMeshProUGUI label, string text)
        {
            if (label != null && !string.Equals(label.text, text, StringComparison.Ordinal))
            {
                label.text = text;
            }
        }

        /// <summary>The key of the explanation shown for the pointer at <paramref name="at"/> (in its parent's px), or null.</summary>
        public virtual string HintAt(Vector2 at) => Env.Look.HintOf(Def.Id) ?? Env.Look.HintOf(Def.Label);

        /// <summary>The highlight role when focused.</summary>
        protected MenuTextRole RoleOf(bool focused) => !Enabled ? MenuTextRole.Disabled : focused ? MenuTextRole.Highlight : MenuTextRole.Normal;

        /// <summary>The label with <c>{row.x}</c> replaced (row templates).</summary>
        internal Func<string, string> Substitute { get; set; }

        /// <summary>A text key's text; a label with <c>{row.x}</c> is literal text after substitution.</summary>
        protected string TextOf(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            if (key.IndexOf('{') >= 0)
            {
                return Substitute != null ? Substitute(key) : key;
            }

            return Env.Look.Get(key);
        }
    }
}
