using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Presentation.Effects;
using Populous.Presentation.Models;
using Populous.Simulation;
using Populous.Simulation.Commands;
using Populous.Simulation.Events;
using Populous.Simulation.Pieces;
using Populous.Simulation.Spells;
using Populous.Simulation.Triggers;
using Populous.UI.Hud;
using Populous.UI.Hud.Announcements;
using Populous.UI.Hud.Panel;
using Populous.UI.Slots.Sources;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.App.Matches
{
    /// <summary>
    /// The HUD announcements of a match: starts the found-reward flights of the local tribe from the <c>reward-announce</c> cue
    /// and the shaman-death sparkles from <see cref="ShamanLife.Died"/>, lands the reward with <see cref="LandRewardCommand"/>
    /// when its flight arrives (as the original's single-player game), and gives the director the panel's anchors, the effect
    /// strips and the building models.
    /// </summary>
    public sealed class MatchAnnouncements : IAnnounceHost, IAnnounceAnchors, IAnnounceArt, ISimEventListener, IDisposable
    {
        /// <summary>The cue of a found reward (effect <c>reward-reveal</c>).</summary>
        public const string RewardCue = "reward-announce";

        /// <summary>Panel page of the spells.</summary>
        public const string SpellsPage = "spells";

        /// <summary>Panel page of the buildings.</summary>
        public const string BuildingsPage = "buildings";

        // Model units a cell (constant.dat: 512 world units a cell; models are half that scale) [P].
        private const float UnitsPerCell = 256f;

        private static readonly Vector2Int ScannerCentre = new Vector2Int(50, 57);

        private readonly HudRoot _root;
        private readonly SidePanelPresenter _panel;
        private readonly SpellSlotSource _spells;
        private readonly ThingAnchorPort _things;
        private readonly Dictionary<long, AnnounceModel> _models = new Dictionary<long, AnnounceModel>();
        private readonly List<int> _triangles = new List<int>(1024);
        private readonly List<Vector3> _vertices = new List<Vector3>(1024);
        private readonly List<Vector2> _uvs = new List<Vector2>(1024);
        private IWorldView _world;
        private ICommandSink _commands;
        private CommandOrigin _origin;
        private TribeId _local;
        private int _rewardCue = -1;

        /// <summary>The announcements on <paramref name="root"/>'s live layer, over <paramref name="panel"/>'s buttons.</summary>
        public MatchAnnouncements(HudRoot root, SidePanelPresenter panel, SpellSlotSource spells, ThingAnchorPort things)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _panel = panel;
            _spells = spells;
            _things = things;
            Director = new AnnouncementDirector(this, this, this, 0x1234u);
            View = new AnnouncementView(root.Layer(HudLayer.Live), Director, this) { SpellIcon = spell => _spells?.IconOf(spell) };
            root.Add(View);
        }

        /// <summary>The sequences.</summary>
        public AnnouncementDirector Director { get; }

        /// <summary>Their drawing.</summary>
        public AnnouncementView View { get; }

        /// <summary>Where the interface sounds go (set before <see cref="Bind"/>); none: silent.</summary>
        public IEffectSounds Sounds { get; set; }

        /// <summary>The effect strips (sparkles, trails).</summary>
        public EffectSpriteSet Sprites { get; set; }

        /// <summary>The building models and their atlases.</summary>
        public ModelViewContext Models { get; set; }

        /// <summary>Follows the match of <paramref name="world"/> for <paramref name="local"/>; landings go to <paramref name="commands"/>.</summary>
        public void Bind(IWorldView world, TribeId local, ICommandSink commands, Func<bool> paused)
        {
            _world = world;
            _local = local;
            _commands = commands;
            _origin = new CommandOrigin(local, CommandSource.Human);
            _rewardCue = world != null && world.Definitions.Content.Tables.Cues.TryGet(RewardCue, out int cue) ? cue : -1;
            Director.LocalTribe = local.Raw;
            View.Paused = paused;
            Director.Clear();
            _models.Clear();
        }

        /// <summary>Leaves the match: everything ends.</summary>
        public void Unbind()
        {
            Director.Clear();
            _world = null;
            _commands = null;
            _models.Clear();
        }

        /// <summary>The skip key (the original action 0x5a).</summary>
        public void Skip() => Director.Skip();

        /// <inheritdoc/>
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            if (_world == null)
            {
                return;
            }

            for (int i = 0; i < events.Length; i++)
            {
                SimEvent e = events[i];
                if (e.Kind == EffectEvents.Cue && _rewardCue >= 0 && EffectEvents.ReadCue(in e) == _rewardCue)
                {
                    OnReward(in e);
                }
                else if (e.Kind == ShamanLife.Died)
                {
                    Director.ShamanDeath(TribeRaw(e.A), TribeRaw(e.B));
                }
            }
        }

        private void OnReward(in SimEvent e)
        {
            EntityId effect = EffectEvents.ReadEffect(in e);
            if (!_world.Entities.Effects.TryRead(effect, out int slot))
            {
                return;
            }

            ref readonly Populous.Simulation.Entities.EffectData data = ref _world.Entities.Effects.Read(slot);
            if (data.Beneficiary != _local)
            {
                return; // The local tribe's finds only
            }

            AnnounceRewardKind kind = AnnounceRewardKind.Mana;
            int definition = -1;
            if (RewardPieces.TryLook(_world.Definitions.Content, EffectEvents.ReadParam(in e), out RewardLook look))
            {
                kind = look.Kind == RewardLookKind.Spell ? AnnounceRewardKind.Spell
                    : look.Kind == RewardLookKind.Building ? AnnounceRewardKind.Building : AnnounceRewardKind.Mana;
                definition = look.Definition;
            }

            Vector2Int? origin = OnScreen(data.TargetEntity, out Vector2Int at) || OnScreen(data.Source, out at) ? at : (Vector2Int?)null;
            Director.Reward(kind, definition, origin, effect.Raw);
        }

        // The discovery's point in virtual pixels when the 3D view shows it.
        private bool OnScreen(EntityId thing, out Vector2Int at)
        {
            at = default;
            if (thing.IsNone || _things == null || !_things.TryAnchor(thing, out Vector2 screen, out bool hidden) || hidden)
            {
                return false;
            }

            float scale = Math.Max(0.0001f, _root.Scaler.Scale);
            at = new Vector2Int(Mathf.RoundToInt(screen.x / scale), Mathf.RoundToInt((UnityEngine.Screen.height - screen.y) / scale));
            return View3D.Contains(at);
        }

        private static int TribeRaw(long raw) => raw >= 0 && raw <= TribeId.MaxTribes ? (int)raw : 0;

        // ---- IAnnounceHost ----

        /// <inheritdoc/>
        public void PlaySound(string sound) => Sounds?.Play(sound, EntityId.None, default(WorldCoord), _local, EffectSoundFlags.Interface);

        /// <inheritdoc/>
        public void StopSound(string sound) => Sounds?.Stop(sound, EntityId.None);

        /// <inheritdoc/>
        public void ShowPanel() => _root.Scaler.PanelVisible = true;

        /// <inheritdoc/>
        public void ShowSpells() => _panel?.Show(SpellsPage);

        /// <inheritdoc/>
        public void ShowBuildings() => _panel?.Show(BuildingsPage);

        /// <inheritdoc/>
        public void Land(ulong token)
        {
            if (_commands != null && EntityId.TryFromRaw(token, out EntityId effect))
            {
                _commands.Submit(new LandRewardCommand(effect), _origin);
            }
        }

        /// <inheritdoc/>
        public void ReleaseMana()
        {
            if (_commands != null && _world != null && _world.Tribes.PendingMana(_local) > 0 && _world.Tribes.PendingManaDelay(_local) > 0)
            {
                _commands.Submit(new Populous.Simulation.Tribes.ReleaseManaCommand(), _origin);
            }
        }

        // ---- IAnnounceAnchors ----

        /// <inheritdoc/>
        public Vector2Int Screen
        {
            get
            {
                Vector2 size = _root.Scaler.VirtualSize;
                return new Vector2Int(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y));
            }
        }

        /// <inheritdoc/>
        public RectInt View3D
        {
            get
            {
                Vector2Int screen = Screen;
                int panel = _root.Scaler.PanelVisible ? Mathf.RoundToInt(_root.Scaler.PanelVirtualWidth) : 0;
                return new RectInt(panel, 0, Math.Max(1, screen.x - panel), screen.y);
            }
        }

        /// <inheritdoc/>
        RectInt IAnnounceAnchors.View => View3D;

        /// <inheritdoc/>
        public Vector2Int OffScreenOrigin => ScannerCentre;

        /// <inheritdoc/>
        public bool TryShamanIcon(out Vector2Int centre)
        {
            centre = SidePanelPresenter.ShamanCentre;
            return _panel != null;
        }

        /// <inheritdoc/>
        public bool TryTribeIcon(int tribe, out Vector2Int centre)
        {
            centre = default;
            return _panel != null && tribe > 0 && tribe <= TribeId.MaxTribes && _panel.TryTribeIconCentre(TribeId.FromRaw(tribe), out centre);
        }

        /// <inheritdoc/>
        public bool TrySpellButton(int spell, out Vector2Int centre)
        {
            centre = default;
            int slot = _spells != null ? _spells.SlotOf(spell) : -1;
            return _panel != null && slot >= 0 && _panel.TryItemCentre(SpellsPage, slot, out centre);
        }

        /// <inheritdoc/>
        public bool TryBuildingButton(int building, out Vector2Int centre)
        {
            centre = default;
            int button = ButtonOf(building);
            return _panel != null && button >= 0 && _panel.TryItemCentre(BuildingsPage, button, out centre);
        }

        private int ButtonOf(int building)
        {
            if (_world == null || (uint)building >= (uint)_world.Definitions.BuildingCount)
            {
                return -1;
            }

            var source = _panel?.SourceOf(BuildingsPage) as BuildingSlotSource;
            string id = _world.Definitions.Building(Populous.Simulation.Entities.DefinitionIndex.FromInt(building)).Id;
            return source != null ? source.SlotOf(id) : -1;
        }

        // ---- IAnnounceArt ----

        /// <inheritdoc/>
        public bool TryStrip(string id, out IReadOnlyList<Texture2D> frames)
        {
            frames = null;
            if (Sprites == null || !Sprites.TryGet(id, out EffectStrip strip) || strip.Frames == null || strip.Frames.Length == 0)
            {
                return false;
            }

            frames = strip.Frames;
            return true;
        }

        /// <inheritdoc/>
        public bool TryBuildingModel(int building, int tribe, out AnnounceModel model)
        {
            model = null;
            if (Models == null || _world == null || building < 0)
            {
                return false;
            }

            long key = ((long)building << 8) | (uint)tribe;
            if (_models.TryGetValue(key, out model))
            {
                return model != null;
            }

            var definition = Populous.Simulation.Entities.DefinitionIndex.FromInt(building);
            ModelLook look = Models.LookOf(Populous.Core.Identity.EntityKind.Building, definition, 0);
            ModelShape shape = look != null && !look.IsPlaceholder && look.ChoiceCount > 0 ? look.Get(0, Models.LayerOf(TribeId.FromRaw(tribe))) : null;
            model = shape?.Mesh != null && shape.Mesh.isReadable ? Convert(shape.Mesh, Models.AtlasFor(TribeId.FromRaw(tribe))) : null;
            _models[key] = model;
            return model != null;
        }

        // Our model meshes hold cells (the original's 256 model units each), every face with its own corners; a quad is the two
        // triangles (a, a+1, a+2), (a, a+2, a+3) of ModelGeometry.
        private AnnounceModel Convert(Mesh mesh, Texture atlas)
        {
            _vertices.Clear();
            _uvs.Clear();
            mesh.GetVertices(_vertices);
            mesh.GetUVs(0, _uvs);
            if (_uvs.Count != _vertices.Count)
            {
                return null;
            }

            var corners = new List<Vector3>(_vertices.Count);
            var uvs = new List<Vector2>(_vertices.Count);
            var starts = new List<int>(_vertices.Count / 3 + 1);
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                _triangles.Clear();
                mesh.GetTriangles(_triangles, sub);
                for (int t = 0; t + 2 < _triangles.Count; t += 3)
                {
                    int a = _triangles[t], b = _triangles[t + 1], c = _triangles[t + 2];
                    bool quad = t + 5 < _triangles.Count && _triangles[t + 3] == a && _triangles[t + 4] == c && b == a + 1 && c == a + 2
                        && _triangles[t + 5] == a + 3;
                    starts.Add(corners.Count);
                    Add(corners, uvs, a);
                    Add(corners, uvs, b);
                    Add(corners, uvs, c);
                    if (quad)
                    {
                        Add(corners, uvs, a + 3);
                        t += 3;
                    }
                }
            }

            starts.Add(corners.Count);
            return new AnnounceModel(corners.ToArray(), uvs.ToArray(), starts.ToArray(), atlas);
        }

        private void Add(List<Vector3> corners, List<Vector2> uvs, int vertex)
        {
            corners.Add(_vertices[vertex] * UnitsPerCell);
            uvs.Add(_uvs[vertex]);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Unbind();
            View.Dispose();
        }
    }
}
