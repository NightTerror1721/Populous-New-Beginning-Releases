using System;
using System.Collections.Generic;
using Populous.Data.Ui;
using TMPro;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>What a widget works with (one per open screen).</summary>
    public sealed class WidgetEnv
    {
        /// <summary>Look.</summary>
        public MenuLook Look;

        /// <summary>Settings and data.</summary>
        public SettingBinding Binding;

        /// <summary>Actions and conditions.</summary>
        public ActionRegistry Actions;

        /// <summary>The menus.</summary>
        public MenuStack Stack;

        /// <summary>The screen.</summary>
        public ScreenDef Screen;

        /// <summary>The screen's argument.</summary>
        public string Argument;

        /// <summary>Labels.</summary>
        public TextPool Texts;

        /// <summary>Widgets (lists build row widgets).</summary>
        public WidgetFactory Factory;

        /// <summary>Runs an action (with its confirmation key or null).</summary>
        public Action<string, string> Run;

        /// <summary>Starts rebinding input action <c>bind</c> (key-bind widgets).</summary>
        public Action<string> Rebind;

        /// <summary>The template draws framed buttons (dialogs).</summary>
        public bool FramedButtons;

        /// <summary>True in the main menus (a backdrop screen is open): front-end boxes, below the logo, no dim.</summary>
        public bool FrontEnd;

        /// <summary>The box look (tiles and opacity) of the context.</summary>
        public Data.Ui.BoxStyle Box;

        /// <summary>The screen's open dropdown (its list is drawn and fed by the screen), or null.</summary>
        public SelectorView OpenList;

        /// <summary>The number field being typed in, or null.</summary>
        public NumberInputView Editing;

        /// <summary>Dark panels (a columns screen): values read in the ink, fields get boxes.</summary>
        public bool Dark;

        /// <summary>Accept (Space, Enter) held on the top screen this frame: a roll runs 4 times faster (the original's
        /// credits).</summary>
        public bool Hurry;
    }
}
