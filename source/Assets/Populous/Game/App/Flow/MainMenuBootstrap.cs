using Populous.Presentation.Selection;
using Populous.UI.Menus;
using Populous.App.Original;
using UnityEngine;

namespace Populous.App.Flow
{
    /// <summary>
    /// The main menu scene (plan F13.10): opens <c>main</c> (backdrop 0, logo, single player → levels, load, continue,
    /// options, quit), keeps it open, and drives the front end's light and shadows (D19) with the original arrow as pointer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuBootstrap : MonoBehaviour
    {
        private const string MainScreen = "main";

        [SerializeField, Tooltip("The clip table (Populous > Import original content > Import audio); empty in the editor = the default one.")]
        private Populous.Audio.Clips.BuiltInAudioClips _audioClips;

        private MenuServices _services;
        private MenuLightingView _lighting;
        private Camera _camera;
        private Matches.MatchAudio _audio;
        private bool _updateShown;

        private void Start()
        {
            _services = GameFlow.Ensure();
            _services.Host.Scale = null;
            _services.Host.Stack.CloseAll();
            _services.Host.Actions.Register("game.quitAsk", (c, arg) => _services.Host.Run("game.quit", "orig.1212"));
            _services.Host.Open(MainScreen);
            _updateShown = _services.Updates.Available;
            _services.Updates.Ask();
            _services.Binder.Changed += _services.Updates.Ask; // the option turned on
            _services.Saves.SavesChanged(); // F17.3: a match may have saved since Continue last looked
            if (GameFlow.LoadError != null)
            {
                _services.Saves.ShowMessage(_services.Host.Look.Get("orig.1816") + "\n" + GameFlow.LoadError); // F17.3: a save that did not load
                GameFlow.LoadError = null;
            }
            _lighting = new MenuLightingView(_services.Host.Look);
            if (_lighting.PointerTexture != null)
            {
                Cursor.visible = false;
            }

            if (Camera.main == null)
            {
                _camera = new GameObject("Menu camera").AddComponent<Camera>();
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = Color.black;
                _camera.cullingMask = 0;
            }

            StartAudio();
        }

        // F14.6: the front end's interface sounds (no match: the director plays fixed voices only).
        private void StartAudio()
        {
            _audio = Matches.MatchAudio.Create(Matches.MatchAudioContent.Load(GameAssets.Current.Clips(_audioClips)), transform);
            if (_audio == null)
            {
                return;
            }

            if (FindAnyObjectByType<AudioListener>(FindObjectsInactive.Include) == null)
            {
                Camera listener = Camera.main != null ? Camera.main : _camera;
                if (listener != null)
                {
                    listener.gameObject.AddComponent<AudioListener>();
                }
            }

            _audio.ApplySettings(_services.Settings); // F14.10: volumes and the music set before the music starts
            _audio.Bind(null);
            _services.Host.Sounds = _audio;
            _services.Binder.Changed += OnSettingsChanged;
        }

        private void OnSettingsChanged() => _audio?.ApplySettings(_services.Settings);

        private void LateUpdate()
        {
            if (_services == null)
            {
                return;
            }

            ScreenHost host = _services.Host;
            if (host.Stack.Count == 0 && !GameFlow.Leaving)
            {
                host.Open(MainScreen); // the main menu never closes: Esc on it asks to quit
            }

            ShowUpdate(host);
            _lighting.Enabled = _services.Settings.MenuLight;
            _lighting.PointerScale = CursorSize.ScaleOf(_services.Settings.CursorSizeStep, Screen.height) / host.CurrentScale;
            Vector2? cursor = null;
            if (Application.isFocused && _services.Input.TryPointer(out Vector2 p))
            {
                float scale = host.CurrentScale;
                cursor = new Vector2(p.x / scale, (Screen.height - p.y) / scale);
            }

            _lighting.Tick(host.ViewOf(MainScreen), cursor, Time.unscaledDeltaTime, host.TopView);
            _audio?.UpdateWithoutWorld(Time.unscaledDeltaTime);
        }

        // The answer comes with the menu open: its line is added (or taken, the option off) while nothing is over the menu.
        private void ShowUpdate(ScreenHost host)
        {
            if (host.Stack.Top != MainScreen || host.IsPressed || GameFlow.Leaving)
            {
                return;
            }

            bool available = _services.Updates.Available;
            if (available != _updateShown)
            {
                _updateShown = available;
                host.RebuildViews();
            }

            if (_services.Updates.TakeImportant())
            {
                host.Open(Updates.UpdateNotice.ScreenId);
            }
        }

        private void OnDestroy()
        {
            Cursor.visible = true;
            _lighting?.Dispose();
            _services?.Host.Actions.Unregister("game.quitAsk");
            if (_services?.Binder != null)
            {
                _services.Binder.Changed -= OnSettingsChanged;
                _services.Binder.Changed -= _services.Updates.Ask;
            }

            if (_services != null && ReferenceEquals(_services.Host.Sounds, _audio))
            {
                _services.Host.Sounds = Populous.UI.Audio.UiSoundPort.Silent;
            }

            _audio?.Dispose();
            _audio = null;
        }
    }
}
