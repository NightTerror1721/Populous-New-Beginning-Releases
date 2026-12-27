using Populous.App.Content;
using Populous.App.Original;
using Populous.Core.Identity;
using Populous.Data.Ui;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.UI.Hud;
using Populous.UI.Hud.Panel;
using Populous.UI.Hud.Rendering;
using Populous.UI.Hud.Ports;
using Populous.UI.Info;
using Populous.UI.Text;
using Populous.UI.Tooltips;
using Populous.UI.Scanner;
using Populous.UI.Slots;
using Populous.UI.Slots.Sources;
using Populous.UI.Theme;
using UnityEngine;

namespace Populous.App.Matches
{
    /// <summary>
    /// Builds the in-game HUD and binds it to a running match (plan F13.1, D16): used by the viewer now and by the match scene
    /// in F13.10. Owns the <see cref="HudRoot"/> and the <see cref="HudWorld"/> adapter; adds the presenters of the parts
    /// built so far (F13.1: the panel's background; F13.4: the side panel with its pages, from <c>hud.json</c>). Themes come from <c>Resources/Ui/Themes</c> (made by
    /// <c>Populous &gt; Import &gt; HUD sprites</c>); without them a sprite-less theme keeps the layout working.
    /// </summary>
    public sealed class MatchHudInstaller
    {
        /// <summary>The theme used until the options screen saves one (Q2: Modern in the original style).</summary>
        public const string DefaultTheme = "Modern";

        private readonly HudWorld _world = new HudWorld();
        private readonly FollowerSlotSource _followers = new FollowerSlotSource();
        private readonly SpellSlotSource _spells = new SpellSlotSource();
        private MatchRunner _runner;

        /// <summary>Builds the HUD under <paramref name="parent"/> in the theme <paramref name="themeName"/>.</summary>
        public MatchHudInstaller(Transform parent, string themeName = DefaultTheme, ThingInfoStyle infoStyle = null)
        {
            Root = HudRoot.Create(parent, LoadTheme(themeName));
            Root.Add(new PanelBackgroundPresenter(Root.Layer(HudLayer.Static)));
            Sources.Register(_spells);
            Sources.Register(new BuildingSlotSource());
            Sources.Register(_followers);
            Actions = new HudSlotActions(_followers);
            HudLayout layout = LoadLayout();
            if (layout != null)
            {
                Panel = new SidePanelPresenter(Root.Layer(HudLayer.Slots), Root.Layer(HudLayer.Live), layout, Sources, Actions);
                Root.Add(Panel);
            }

            ScannerSettings scanner = LoadScannerSettings();
            if (scanner != null)
            {
                // After the panel: its input sits on top of the panel's in the live layer.
                Scanner = new ScannerPresenter(Root.Layer(HudLayer.Scanner), Root.Layer(HudLayer.Live), layout, scanner);
                Root.Add(Scanner);
            }

            // The spectator's tribe bar at the top of the 3D view, shown only while the match is watched.
            SpectatorTexts = new Populous.UI.Hud.Spectator.SpectatorTexts(Text);
            Spectator = new Populous.UI.Hud.Spectator.SpectatorTribeBar(Root.Layer(HudLayer.Live)) { Texts = SpectatorTexts };
            Root.Add(Spectator);
            if (Panel != null)
            {
                Root.Add(new ShamanSpellsPage(() => Panel.Show(ShamanSpellsPage.PageId)) { Strip = Spectator });
            }

            // F19.6 §9.4: the victory gargoyle's bar, top centre of the 3D view (under the spectator's strip while it shows).
            Root.Add(new VictoryBar(Root.Layer(HudLayer.Live)) { Strip = Spectator });

            // F19.7 P8/P11: the spectator's event feed (top right) and the director's badge (on the popups: it stays in cinema mode).
            SpectatorFeed = new Populous.UI.Hud.Spectator.SpectatorEventFeed(Root.Layer(HudLayer.Live)) { Texts = SpectatorTexts };
            Root.Add(SpectatorFeed);

            // F19.7 P10/P9: the AI plan bubbles under the strip (key I) and the tribe card carousel while touring.
            SpectatorPlans = new Populous.UI.Hud.Spectator.SpectatorPlanBubbles(Root.Layer(HudLayer.Live)) { Texts = SpectatorTexts, Strip = Spectator };
            Root.Add(SpectatorPlans);
            SpectatorCard = new Populous.UI.Hud.Spectator.SpectatorTribeCard(Root.Layer(HudLayer.Live)) { Texts = SpectatorTexts, Strip = Spectator };
            Root.Add(SpectatorCard);
            SpectatorBadge = new Populous.UI.Hud.Spectator.SpectatorBadge(Root.Layer(HudLayer.Popups)) { Texts = SpectatorTexts };
            Root.Add(SpectatorBadge);

            // F19.7 P14: the stats screen (Tab) and the end summary, on the popups (they stay in cinema mode).
            SpectatorStats = new Populous.UI.Hud.Spectator.SpectatorStatsScreen(Root.Layer(HudLayer.Popups)) { Texts = SpectatorTexts };
            Root.Add(SpectatorStats);
            SpectatorSummary = new Populous.UI.Hud.Spectator.SpectatorSummary(Root.Layer(HudLayer.Popups)) { Texts = SpectatorTexts };
            Root.Add(SpectatorSummary);

            // The level status panel (key S).
            LevelStatus = new LevelStatusPanel(Root.Layer(HudLayer.Popups), Text);
            Root.Add(LevelStatus);

            // The reward and shaman-death announcements over the 3D view and the panel.
            Announcements = new MatchAnnouncements(Root, Panel, _spells, Anchors);

            // F13.6: the info popups on the popup layer (the composition root updates Info, the view draws it).
            Info = new ThingInfoPresenter(infoStyle);
            InfoView = new ThingInfoPanelView(Info, Root.Layer(HudLayer.Popups));
            Root.Add(InfoView);

            // F13.6: one tooltip box over everything (after the popups: drawn above them).
            Tooltips = new TooltipService(TooltipService.DefaultPanelDelay, infoStyle != null ? infoStyle.TooltipDelaySeconds : 0.4f);
            // F13.11.6: tooltips take our rich-text tags, with the HUD icons inline (mouse glyphs as fallback).
            RichContext = new MatchRichTextContext(LoadTextStyles(), Text);
            var tooltipText = new RichText(RichContext, name =>
            {
                _icons.Use(Root.Atlas);
                return _icons.Ensure(name);
            });
            Root.Add(new TooltipView(Tooltips, Root.Layer(HudLayer.Popups))
            {
                Format = text => tooltipText.Format(text),
                Icons = _icons,
            });

            // The end-of-level banner on the popup layer.
            Root.Add(new EndBannerView(EndBanner, Root.Layer(HudLayer.Popups), Text, () => Flow.GameFlow.Services?.Fonts ?? GameAssets.Current.Fonts));

            // The pause word at the bottom-right corner, on the popup layer.
            PauseLabel = new PauseLabelView(Root.Layer(HudLayer.Popups), Text);
            Root.Add(PauseLabel);

            // F13.7: the message stack and its box (the box above the popups, below nothing else).
            MessageKinds kinds = LoadMessageKinds();
            if (kinds != null)
            {
                Messages = new MatchMessages(Root, kinds, Text) { RichContext = RichContext };
                RichContext.Kinds = kinds;
            }
        }

        private readonly HudIconSprites _icons = new HudIconSprites();

        /// <summary>What the match's rich texts look up (tooltips, the message box; F13.11.6).</summary>
        public MatchRichTextContext RichContext { get; }

        /// <summary>Reads <c>textStyles.json</c> (baked or plain); empty with a warning when missing or malformed.</summary>
        public static TextStyles LoadTextStyles()
        {
            try
            {
                return BakedContentReader.ReadTextStyles();
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is Populous.Data.Content.ContentFormatException)
            {
                Debug.LogWarning("[HUD] textStyles.json: " + e.Message + " (no named colours)");
                return TextStyles.Empty;
            }
        }

        /// <summary>The pause word (set its <see cref="PauseLabelView.IsShown"/> once).</summary>
        public PauseLabelView PauseLabel { get; }

        /// <summary>What the end-of-level banner shows (set each frame by the match's end sequence).</summary>
        public EndBanner EndBanner { get; } = new EndBanner();

        /// <summary>The reward and shaman-death announcements (set their sounds, strips and models before <see cref="Bind"/>).</summary>
        public MatchAnnouncements Announcements { get; }

        /// <summary>The HUD messages (null when <c>messages.json</c> is missing).</summary>
        public MatchMessages Messages { get; }

        /// <summary>The camera the messages move (set before <see cref="Bind"/>).</summary>
        public Populous.UI.Messages.ICameraGoTo MessageCamera { get; set; }

        /// <summary>Reads <c>messages.json</c> (baked or plain); null with a warning when missing or malformed.</summary>
        public static MessageKinds LoadMessageKinds()
        {
            try
            {
                return BakedContentReader.ReadMessageKinds();
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is Populous.Data.Content.ContentFormatException)
            {
                Debug.LogWarning("[HUD] messages.json: " + e.Message + " (no messages)");
                return null;
            }
        }

        /// <summary>When and where the tooltip shows (the composition root feeds it every frame).</summary>
        public TooltipService Tooltips { get; }

        /// <summary>
        /// The game's texts (the original's table and the UI's): the menus' source, so the HUD speaks the language chosen in
        /// the options and follows a change of it (the HUD spoke the system's language); without the menus (a bare viewer
        /// scene) its own, in the system's language.
        /// </summary>
        public ITextSource Text => _text ??= Flow.GameFlow.Services?.Text ?? new LocalizedTextSource(GameAssets.Current.Texts(new UnityTextTables()), WorldTooltipTexts.SystemLanguage);

        private ITextSource _text;
        private TextKey _tipKey;
        private int _tipArg0 = int.MinValue;
        private int _tipArg1 = int.MinValue;
        private string _tipText;

        /// <summary>
        /// The tooltip of the HUD part under <paramref name="pointer"/> (screen, y up) with the original's text, or null:
        /// the side panel's parts and slots, the scanner (753). <paramref name="widget"/> names the part.
        /// </summary>
        public string PanelTooltip(Vector2 pointer, out int widget)
        {
            widget = -1;
            TextKey key = default;
            int a0 = 0, a1 = 0;
            if (Panel != null && Panel.TryGetTooltip(out key, out widget, out a0, out a1))
            {
            }
            else if (Spectator.TryGetTooltip(out string tribeTip, out int button))
            {
                widget = SpectatorWidget + button; // its numbers move: a text of its own, not a key
                return tribeTip;
            }
            else if (SpectatorFeed.TryGetTooltip(out string feedTip, out int line))
            {
                widget = SpectatorWidget + 100 + line;
                return feedTip;
            }
            else if (Scanner != null && Scanner.View != null && Scanner.View.Input != null && Scanner.View.Input.IsRaycastLocationValid(pointer, null))
            {
                key = ScannerTooltip;
                widget = 2000;
            }
            else
            {
                return null;
            }

            // The text is made again only when the key or its numbers change (no string per frame).
            if (_tipText == null || !key.Equals(_tipKey) || a0 != _tipArg0 || a1 != _tipArg1)
            {
                _tipKey = key;
                _tipArg0 = a0;
                _tipArg1 = a1;
                string text = Text.Get(key);
                _tipText = text.IndexOf("{0}", System.StringComparison.Ordinal) >= 0 ? string.Format(text, a0, a1) : text.Replace("{{", "{").Replace("}}", "}");
            }

            return _tipText;
        }

        private static readonly TextKey ScannerTooltip = OriginalText.Id(753);

        // The spectator bar's buttons as tooltip widgets (one each, so moving to the next restarts the wait).
        private const int SpectatorWidget = 3000;

        /// <summary>The info popups (F13.6).</summary>
        public ThingInfoPresenter Info { get; }

        /// <summary>Their view on the popup layer.</summary>
        public ThingInfoPanelView InfoView { get; }

        /// <summary>Where the popups hang (the views and camera of each frame).</summary>
        public ThingAnchorPort Anchors { get; } = new ThingAnchorPort();

        /// <summary>The spectator's tribe bar (set <see cref="Populous.UI.Hud.Spectator.SpectatorTribeBar.Active"/> while watching).</summary>
        public Populous.UI.Hud.Spectator.SpectatorTribeBar Spectator { get; }

        /// <summary>The spectator's event feed (plan F19.7 P8).</summary>
        public Populous.UI.Hud.Spectator.SpectatorEventFeed SpectatorFeed { get; }

        /// <summary>The AI plan bubbles under the spectator's strip (plan F19.7 P10, key I).</summary>
        public Populous.UI.Hud.Spectator.SpectatorPlanBubbles SpectatorPlans { get; }

        /// <summary>The spectator's tribe card carousel (plan F19.7 P9).</summary>
        public Populous.UI.Hud.Spectator.SpectatorTribeCard SpectatorCard { get; }

        /// <summary>The spectator's stats screen (plan F19.7 P14, key Tab).</summary>
        public Populous.UI.Hud.Spectator.SpectatorStatsScreen SpectatorStats { get; }

        /// <summary>The level status panel (key S).</summary>
        public LevelStatusPanel LevelStatus { get; }

        /// <summary>The icon of spell <paramref name="spell"/> on the panel.</summary>
        public string SpellIcon(int spell) => _spells.IconOf(spell);

        /// <summary>The spectator's end summary (plan F19.7 P14).</summary>
        public Populous.UI.Hud.Spectator.SpectatorSummary SpectatorSummary { get; }

        /// <summary>The spectator director's badge (plan F19.7 P11).</summary>
        public Populous.UI.Hud.Spectator.SpectatorBadge SpectatorBadge { get; }

        /// <summary>The spectator overlay's texts.</summary>
        public Populous.UI.Hud.Spectator.SpectatorTexts SpectatorTexts { get; }

        /// <summary>The scanner (F13.5), or null when <c>scanner.json</c> is missing.</summary>
        public ScannerPresenter Scanner { get; }

        /// <summary>The slot sources the pages read (mods add theirs before the layout is read).</summary>
        public SlotSourceRegistry Sources { get; } = new SlotSourceRegistry();

        /// <summary>The side panel, or null when <c>hud.json</c> is missing.</summary>
        public SidePanelPresenter Panel { get; }

        /// <summary>The spell under the pointer on the panel's shown spells page (its range ring), or -1.</summary>
        public int HoveredSpell
        {
            get
            {
                if (Panel == null || Panel.Current < 0 || Panel.Current >= Panel.Pages.Count)
                {
                    return -1;
                }

                Populous.UI.Slots.Views.SlotPagePresenter page = Panel.Pages[Panel.Current];
                return page.Visible && page.Source is SpellSlotSource spells ? spells.SpellOf(page.HoveredKey) : -1;
            }
        }

        /// <summary>Where the panel's presses go; set <see cref="HudSlotActions.Game"/> for spells, buildings and the shaman.</summary>
        public HudSlotActions Actions { get; }

        /// <summary>The panel's selection port (its camera focus is set by the match's input).</summary>
        public MatchSelectionPort SelectionPort { get; } = new MatchSelectionPort();

        /// <summary>The HUD.</summary>
        public HudRoot Root { get; }

        /// <summary>The world adapter (null view until <see cref="Bind"/>).</summary>
        public HudWorld World => _world;

        /// <summary>The theme resource of the options' <c>interface.theme</c> value ("classic" → Classic, anything else → Modern).</summary>
        public static string ThemeFor(string setting) => setting == "classic" ? "Classic" : DefaultTheme;

        /// <summary>Loads the theme <paramref name="name"/> (Classic / Modern), or a sprite-less fallback.</summary>
        public static HudTheme LoadTheme(string name)
        {
            HudTheme theme = GameAssets.Current.Theme(name);
            if (theme != null)
            {
                return theme;
            }

            Debug.LogWarning("[HUD] theme '" + name + "' missing: run Populous > Import > HUD sprites.");
            return HudTheme.Create("fallback", HudScaleRule.Integer, FilterMode.Point, null, false);
        }

        /// <summary>The HUD's keys of the next <see cref="Bind"/>, from the control map (null: none).</summary>
        public IHudKeys Keys { get; set; }

        /// <summary>The interface's sounds of the next <see cref="Bind"/> (plan F14.6); silent by default.</summary>
        public Populous.UI.Audio.IUiSound Sounds { get; set; } = Populous.UI.Audio.UiSoundPort.Silent;

        /// <summary>Shows <paramref name="view"/> for the player of <paramref name="local"/>; presses go to <paramref name="commands"/>.</summary>
        public void Bind(IWorldView view, TribeId local, ICommandSink commands, MatchRunner runner, ICameraPort camera = null,
            ISelectionPort selection = null, IScreenFilter screen = null)
        {
            Unbind();
            _world.Bind(view, local);
            RichContext.World = view;
            _runner = runner;
            _runner?.AddListener(_world);
            if (Messages != null)
            {
                Messages.Bind(view, local, MessageCamera);
                _runner?.AddListener(Messages);
            }

            Announcements.Bind(view, local, commands, runner != null ? () => runner.IsPaused : (System.Func<bool>)null);
            _runner?.AddListener(Announcements);
            var origin = new CommandOrigin(local, CommandSource.Human);
            SelectionPort.World = view;
            SelectionPort.Commands = commands;
            SelectionPort.Origin = origin;
            var context = new HudContext(_world, Root.Theme, Root.Scaler, commands, camera, selection ?? SelectionPort, screen, Root.Gate,
                Root.Surfaces, Root.Atlas, Keys) { Sounds = Sounds ?? Populous.UI.Audio.UiSoundPort.Silent };
            if (Messages != null)
            {
                Messages.Sounds = context.Sounds;
            }

            Actions.Context = context;
            Actions.Origin = origin;
            Root.Bind(context, _world);
        }

        /// <summary>Reads <c>hud.json</c> (baked or plain); null with a warning when missing or malformed.</summary>
        public static HudLayout LoadLayout()
        {
            try
            {
                return BakedContentReader.ReadHudLayout();
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is Populous.Data.Content.ContentFormatException)
            {
                Debug.LogWarning("[HUD] hud.json: " + e.Message + " (the side panel is off)");
                return null;
            }
        }

        /// <summary>Reads <c>scanner.json</c> (baked or plain); null with a warning when missing or malformed.</summary>
        public static ScannerSettings LoadScannerSettings()
        {
            try
            {
                return BakedContentReader.ReadScannerSettings();
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is Populous.Data.Content.ContentFormatException)
            {
                Debug.LogWarning("[HUD] scanner.json: " + e.Message + " (the scanner is off)");
                return null;
            }
        }

        /// <summary>Leaves the match (the panel stays drawn empty).</summary>
        public void Unbind()
        {
            Actions.Context = null;
            SelectionPort.World = null;
            SelectionPort.Commands = null;
            Root.Unbind();
            _runner?.RemoveListener(_world);
            _runner?.RemoveListener(Announcements);
            Announcements.Unbind();
            if (Messages != null)
            {
                _runner?.RemoveListener(Messages);
                Messages.Unbind();
            }

            _runner = null;
            _world.Unbind();
        }

        /// <summary>True when <paramref name="screenPoint"/> (origin bottom-left) is over the HUD.</summary>
        public bool IsOverHud(Vector2 screenPoint) => Root.Gate.IsOverHud(screenPoint);

        /// <summary>
        /// Starts <paramref name="camera"/>'s viewport right of the panel: the 3D view fills the rest of the screen. Cheap when
        /// nothing changed.
        /// </summary>
        public void ApplyViewport(Camera camera)
        {
            if (camera == null || Screen.width <= 0)
            {
                return;
            }

            float left = Root.Cinema ? 0f : Mathf.Clamp01(Root.Scaler.PanelWidthPixels / (float)Screen.width); // cinema: the whole screen
            var rect = new Rect(left, 0f, 1f - left, 1f);
            if (camera.rect != rect)
            {
                camera.rect = rect;
            }
        }

        /// <summary>Destroys the HUD.</summary>
        public void Dispose()
        {
            Unbind();
            Scanner?.Dispose();
            Announcements.Dispose();
            _icons.Dispose();
            if (Root != null)
            {
                Object.Destroy(Root.gameObject);
            }
        }
    }
}
