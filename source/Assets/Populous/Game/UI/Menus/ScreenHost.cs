using System;
using System.Collections.Generic;
using Populous.Assets;
using Populous.Data.Ui;
using Populous.UI.Hud.Rendering;
using Populous.UI.Text;
using Populous.UI.Theme;
using UnityEngine;

namespace Populous.UI.Menus
{
    /// <summary>
    /// The menus (plan F13.9a): its own overlay canvas above the HUD, the <see cref="MenuStack"/> of open screens, the action
    /// registry, the settings binding, the pools. Each frame it builds the views of newly opened screens, drops closed ones
    /// (a dialog shrinks back to its origin first), and gives the top screen the pointer and the keys. Esc runs the top
    /// screen's <c>onBack</c> (else <c>menu.back</c>); an action with a confirmation opens the shared <c>confirm</c> question (a menu screen in the menu's box).
    /// </summary>
    public sealed class ScreenHost : IDisposable
    {
        /// <summary>The shared confirmation question's id (a menu screen, not a message box).</summary>
        public const string ConfirmScreen = "confirm";

        private readonly GameObject _canvasObject;
        private readonly Canvas _canvas;
        private readonly RectTransform _root;
        private readonly RectTransform _parking;
        private readonly List<ScreenView> _views = new List<ScreenView>();
        private readonly List<ScreenView> _closing = new List<ScreenView>();
        private readonly Dictionary<string, Rect> _origins = new Dictionary<string, Rect>(StringComparer.Ordinal);
        private string _pendingConfirm;
        private string _confirmScreen = ConfirmScreen;
        private int _bindingVersion = -1;
        private int _textVersion = -1;
        private ScreenView _pressed;
        private bool _frontEnd;

        /// <summary>A host drawing <paramref name="catalog"/>'s screens with <paramref name="atlas"/>, <paramref name="text"/>, <paramref name="sprites"/> and <paramref name="fonts"/> (null = the project's).</summary>
        public ScreenHost(ScreenCatalog catalog, HudAtlas atlas, ITextSource text, IGameSprites sprites, int sortingOrder = 300, IGameFonts fonts = null)
        {
            Stack = new MenuStack(catalog);
            Actions = new ActionRegistry();
            Binding = new SettingBinding();
            Look = new MenuLook(atlas, text, sprites, fonts);
            Factory = new WidgetFactory();
            _canvasObject = new GameObject("Menus", typeof(RectTransform));
            if (Application.isPlaying)
            {
                UnityEngine.Object.DontDestroyOnLoad(_canvasObject);
            }

            _canvas = _canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = sortingOrder;
            _canvas.pixelPerfect = false;
            _root = ScreenView.NewRect("Root", _canvasObject.transform);
            _parking = ScreenView.NewRect("Parked", _canvasObject.transform);
            _parking.gameObject.SetActive(false);
            Texts = new TextPool(_parking);
            Actions.Register("confirm.yes", (c, arg) =>
            {
                string pending = _pendingConfirm;
                _pendingConfirm = null;
                c.Stack.Close(_confirmScreen);
                if (pending != null)
                {
                    Run(pending, null);
                }
            });
            Binding.RegisterText("confirm.text", () => Look.Get(Stack.IsOpen(_confirmScreen) ? ArgumentOf(_confirmScreen) : null));
        }

        /// <summary>The open screens.</summary>
        public MenuStack Stack { get; }

        /// <summary>The actions and conditions.</summary>
        public ActionRegistry Actions { get; }

        /// <summary>The settings and data widgets show.</summary>
        public SettingBinding Binding { get; }

        /// <summary>The look.</summary>
        public MenuLook Look { get; }

        /// <summary>Widget views.</summary>
        public WidgetFactory Factory { get; }

        /// <summary>Labels.</summary>
        public TextPool Texts { get; }

        /// <summary>Virtual px per screen px: the screen height over 480 unless set (a match uses the HUD's).</summary>
        public Func<float> Scale { get; set; }

        /// <summary>Starts rebinding an input action (key-bind widgets).</summary>
        public Action<string> Rebind { get; set; }

        /// <summary>Raised when Esc reaches no open screen (the game opens its pause menu).</summary>
        public event Action BackWithNothingOpen;

        /// <summary>Views alive (open screens and closing dialogs).</summary>
        public int ViewCount => _views.Count + _closing.Count;

        /// <summary>The view of the top screen, or null.</summary>
        public ScreenView TopView => _views.Count > 0 ? _views[_views.Count - 1] : null;

        /// <summary>The view of open screen <paramref name="id"/>, or null.</summary>
        public ScreenView ViewOf(string id)
        {
            for (int i = _views.Count - 1; i >= 0; i--)
            {
                if (_views[i].Screen.Id == id)
                {
                    return _views[i];
                }
            }

            return null;
        }

        /// <summary>The canvas root (virtual px).</summary>
        public RectTransform Root => _root;

        /// <summary>The current scale.</summary>
        public float CurrentScale => Mathf.Max(0.01f, Scale != null ? Scale() : UnityEngine.Screen.height / (float)Hud.HudScale.VirtualHeight);

        /// <summary>The view in virtual px.</summary>
        public Vector2 ViewSize => new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height) / CurrentScale;

        /// <summary>Opens <paramref name="id"/>; a dialog grows from <paramref name="origin"/> (virtual px) when given.</summary>
        public bool Open(string id, string argument = null, Rect? origin = null)
        {
            if (origin.HasValue)
            {
                _origins[id] = origin.Value;
            }
            else
            {
                _origins.Remove(id);
            }

            bool opened = Stack.Open(id, argument);
            Sync();
            return opened;
        }

        /// <summary>Closes <paramref name="id"/> (and anything above it); a dialog shrinks to <paramref name="origin"/> when given.</summary>
        public bool Close(string id, Rect? origin = null)
        {
            if (origin.HasValue)
            {
                _origins[id] = origin.Value;
            }

            bool closed = Stack.Close(id);
            Sync();
            return closed;
        }

        /// <summary>Closes <paramref name="id"/> (and anything above it) at once, without the shrink.</summary>
        public bool CloseNow(string id)
        {
            _origins.Remove(id);
            bool closed = Stack.Close(id);
            Sync();
            return closed;
        }

        /// <summary>Runs <paramref name="action"/> on the top screen; with <paramref name="confirm"/> (a text key), asks first.</summary>
        public void Run(string action, string confirm)
        {
            if (string.IsNullOrEmpty(action))
            {
                return;
            }

            // The top screen may ask in its own question screen (the pause menu: data `confirm`), else the shared one.
            string asker = Stack.TopScreen?.Confirm ?? ConfirmScreen;
            if (!string.IsNullOrEmpty(confirm) && Stack.Catalog.TryGet(asker, out _))
            {
                _pendingConfirm = action;
                _confirmScreen = asker;
                Stack.Open(asker, confirm);
                return;
            }

            var context = new MenuContext(Stack, Stack.TopScreen, Stack.TopArgument);
            Actions.Run(action, in context);
        }

        /// <summary>True when the menus take the pointer at <paramref name="screen"/> (screen px): a modal screen, or a box under it.</summary>
        public bool CapturesPointer(Vector2 screen)
        {
            if (Stack.BlocksWorld)
            {
                return true;
            }

            Vector2 v = ToVirtual(screen);
            foreach (ScreenView view in _views)
            {
                if (view.Contains(v))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The frame (<c>Time.frameCount</c>) a key last went to a screen: the game ignores that key this frame.</summary>
        public int KeyFrame { get; private set; } = -1;

        /// <summary>The interface's sounds (plan F14.6); silent until a scene sets them.</summary>
        public Populous.UI.Audio.IUiSound Sounds { get; set; } = Populous.UI.Audio.UiSoundPort.Silent;

        // A widget pressed or accepted: the front end's select (0x66 selectfe), else the game's click (0x6a).
        private Populous.Data.Audio.UiSound PressSound => _frontEnd ? Populous.Data.Audio.UiSound.FrontEndSelect : Populous.Data.Audio.UiSound.Click;

        private int _pointerBlockedFrame = -10;
        private int _keysBlockedFrame = -10;

        /// <summary>The frame a press last went to a screen.</summary>
        public int PressFrame { get; private set; } = -1;

        /// <summary>True when the menus take the keyboard (any screen open).</summary>
        public bool CapturesKeys => Stack.Count > 0;

        /// <summary>Where the menus read their input (the Input layer's control map); null: no input.</summary>
        public IMenuInputSource Input { get; set; }

        /// <summary>One frame with <see cref="Input"/>'s input.</summary>
        public void Update()
        {
            MenuInput input = Input != null ? Input.Read() : default;
            int frame = Time.frameCount;
            if (PointerBlocked != null && PointerBlocked())
            {
                _pointerBlockedFrame = frame;
            }

            if (KeysBlocked != null && KeysBlocked())
            {
                _keysBlockedFrame = frame;
            }

            // Blocked this frame or the last (a rebind ends on the key or click it took: that press is not the menu's).
            if (frame - _pointerBlockedFrame <= 1)
            {
                input.Pressed = input.Released = false;
                input.Wheel = 0f;
                input.Key = MenuKey.None;
                input.Typed = '\0';
                input.AcceptHeld = false;
            }
            else if (frame - _keysBlockedFrame <= 1)
            {
                input.Key = MenuKey.None;
                input.Typed = '\0';
                input.AcceptHeld = false;
            }

            Step(input, Time.unscaledDeltaTime);
        }

        /// <summary>True while every input belongs to something else (a key being rebound).</summary>
        public Func<bool> PointerBlocked { get; set; }

        /// <summary>True while the keyboard belongs to something else (the console).</summary>
        public Func<bool> KeysBlocked { get; set; }

        /// <summary>One frame with <paramref name="input"/>, <paramref name="seconds"/> of real time.</summary>
        public void Step(in MenuInput input, float seconds)
        {
            float scale = CurrentScale;
            if (!Mathf.Approximately(_canvas.scaleFactor, scale))
            {
                _canvas.scaleFactor = scale;
            }

            _root.sizeDelta = ViewSize;
            Vector2 size = ViewSize;
            if (size != _builtSize)
            {
                // A columns screen fixes its scale when built (the skirmish): a new resolution builds it again (first release).
                bool columns = _builtSize != Vector2.zero && HasColumnsView();
                _builtSize = size;
                if (columns)
                {
                    RebuildViews();
                }
            }

            Sync();
            int binding = Binding.Version, text = Look.Text != null ? Look.Text.Version : 0;
            bool changed = binding != _bindingVersion || text != _textVersion;
            _bindingVersion = binding;
            _textVersion = text;
            foreach (ScreenView v in _views)
            {
                v.Resize(ViewSize);
                if (changed)
                {
                    v.Invalidate();
                }
            }

            ScreenView top = TopView;
            if (top != null)
            {
                Handle(top, input);
            }
            else if (input.Key == MenuKey.Back)
            {
                BackWithNothingOpen?.Invoke();
            }

            Sync();
            ScreenView shown = TopView;
            foreach (ScreenView v in _views)
            {
                v.Env.Hurry = input.AcceptHeld && v == shown;
                v.Tick(seconds);
            }

            for (int i = _closing.Count - 1; i >= 0; i--)
            {
                _closing[i].Tick(seconds);
                if (_closing[i].Gone)
                {
                    _closing[i].Dispose();
                    _closing.RemoveAt(i);
                }
            }
        }

        /// <summary>Closes everything at once and destroys the canvas.</summary>
        public void Dispose()
        {
            Stack.CloseAll();
            foreach (ScreenView v in _views)
            {
                v.Dispose();
            }

            foreach (ScreenView v in _closing)
            {
                v.Dispose();
            }

            _views.Clear();
            _closing.Clear();
            if (_canvasObject != null)
            {
                ScreenView.Drop(_canvasObject);
            }

            Look.Dispose();
        }

        /// <summary>
        /// Draws with <paramref name="atlas"/> from now on (the options' theme changed): every view is built again at once, without
        /// the closing animation. The caller disposes the old atlas.
        /// </summary>
        public void UseAtlas(HudAtlas atlas)
        {
            Look.Atlas = atlas;
            RebuildViews();
        }

        /// <summary>Draws with <paramref name="fonts"/> from now on: every view is built again at once, as with <see cref="UseAtlas"/>.</summary>
        public void UseFonts(IGameFonts fonts)
        {
            Look.UseFonts(fonts);
            RebuildViews();
        }

        /// <summary>True while a press is held on a screen (building the views again would lose it).</summary>
        public bool IsPressed => _pressed != null;

        /// <summary>Builds every open screen again at once, without the closing animation (a <c>visibleIf</c> changed while it was open).</summary>
        public void RebuildViews()
        {
            foreach (ScreenView v in _views)
            {
                v.Dispose();
            }

            foreach (ScreenView v in _closing)
            {
                v.Dispose();
            }

            _views.Clear();
            _closing.Clear();
            _pressed = null;
            _origins.Clear();
            Sync();
        }

        private Vector2 _builtSize;

        private bool HasColumnsView()
        {
            foreach (ScreenView v in _views)
            {
                if (v.Screen.Template == ScreenTemplate.Columns)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Builds views for newly opened screens and drops the views of closed ones.</summary>
        public void Sync()
        {
            int keep = 0;
            while (keep < _views.Count && keep < Stack.Count && ReferenceEquals(_views[keep].Screen, Stack[keep])
                && string.Equals(_views[keep].Argument, Stack.ArgumentAt(keep), StringComparison.Ordinal))
            {
                keep++;
            }

            for (int i = _views.Count - 1; i >= keep; i--)
            {
                ScreenView gone = _views[i];
                _views.RemoveAt(i);
                if (_pressed == gone)
                {
                    _pressed = null;
                }

                if (_origins.TryGetValue(gone.Screen.Id, out Rect origin) && gone.BeginClose(origin))
                {
                    _closing.Add(gone);
                }
                else
                {
                    gone.Dispose();
                }

                _origins.Remove(gone.Screen.Id);
            }

            bool frontEnd = false;
            for (int i = 0; i < Stack.Count; i++)
            {
                frontEnd |= Stack[i].Template == ScreenTemplate.Backdrop;
            }

            _frontEnd = frontEnd;
            if (!frontEnd && keep < Stack.Count)
            {
                Sounds.Play(Populous.Data.Audio.UiSound.OpenWindow);
            }

            BoxStyle box = Stack.Catalog.BoxFor(frontEnd ? BoxContext.FrontEnd : BoxContext.InGame);
            Look.SetInk(box.InkRamp, box.InkShadow, box.InkShadowOffset, box.InkFont); // the message box's gold ramp + hard shadow (1.5)
            if (!frontEnd && Stack.Count > 0)
            {
                Look.SetShadow(new Vector2(box.Shadow, box.Shadow), box.Shadow > 0); // no light in game: a fixed shadow (the front end's moves, MenuLightingView)
            }
            for (int i = keep; i < Stack.Count; i++)
            {
                ScreenDef screen = Stack[i];
                var env = new WidgetEnv
                {
                    Look = Look,
                    Binding = Binding,
                    Actions = Actions,
                    Stack = Stack,
                    Screen = screen,
                    Argument = Stack.ArgumentAt(i),
                    Texts = Texts,
                    Factory = Factory,
                    Run = Run,
                    Rebind = id => Rebind?.Invoke(id),
                    FrontEnd = frontEnd,
                    Box = box,
                };
                Rect? origin = _origins.TryGetValue(screen.Id, out Rect o) ? o : (Rect?)null;
                _views.Add(new ScreenView(env, _root, ViewSize, origin));
            }

            // One menu box at a time, as the original: a screen under another menu (not a dialog) hides its box; a backdrop
            // keeps its picture and logo.
            bool menuAbove = false;
            for (int i = _views.Count - 1; i >= 0; i--)
            {
                _views[i].Covered = menuAbove;
                menuAbove |= _views[i].Screen.Template != ScreenTemplate.Dialog;
            }

            if (Stack.Count == 0)
            {
                _pendingConfirm = null;
            }
        }

        private void Handle(ScreenView top, in MenuInput input)
        {
            if (input.Pointer.HasValue)
            {
                Vector2 at = ToVirtual(input.Pointer.Value);
                top.Pointer(at);
                if (input.Wheel != 0f)
                {
                    top.Wheel(at, input.Wheel, input.Shift);
                }

                if (input.Pressed)
                {
                    _pressed = top;
                    if (top.Press(at))
                    {
                        PressFrame = Time.frameCount;
                        Sounds.Play(PressSound);
                    }
                }
            }

            if (input.Released && _pressed != null)
            {
                ScreenView pressed = _pressed;
                _pressed = null;
                pressed.Release();
            }

            if (input.Typed != '\0' && Stack.Count > 0 && TopView == top && top.Type(input.Typed))
            {
                KeyFrame = Time.frameCount;
                if (input.Typed == ' ')
                {
                    return; // a space typed into a text field is not also Accept
                }
            }

            if (input.Key == MenuKey.None || Stack.Count == 0 || TopView != top)
            {
                return;
            }

            bool used = top.Key(input.Key);
            if (used && input.Key == MenuKey.Accept)
            {
                Sounds.Play(PressSound);
            }
            if (!used && input.Key == MenuKey.Back)
            {
                Run(top.Screen.OnBack ?? "menu.back", null);
                used = true;
            }

            // A modal screen owns the keyboard; a non-modal one (the message box) only the keys it used.
            if (used || top.Screen.Modal)
            {
                KeyFrame = Time.frameCount;
            }
        }

        private string ArgumentOf(string id)
        {
            for (int i = Stack.Count - 1; i >= 0; i--)
            {
                if (Stack[i].Id == id)
                {
                    return Stack.ArgumentAt(i);
                }
            }

            return null;
        }

        private Vector2 ToVirtual(Vector2 screen)
        {
            float scale = CurrentScale;
            return new Vector2(screen.x / scale, (UnityEngine.Screen.height - screen.y) / scale);
        }
    }
}
