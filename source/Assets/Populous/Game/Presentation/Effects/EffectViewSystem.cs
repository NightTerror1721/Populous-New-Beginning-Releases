using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Presentation.Effects.Shapes;
using Populous.Presentation.Effects.Shots;
using Populous.Presentation.Effects.Sprites;
using Populous.Presentation.Entities;
using Populous.Presentation.People;
using Populous.Presentation.Terrain;
using Populous.Simulation;
using Populous.Simulation.Events;
using Populous.Simulation.Pieces;
using Populous.Simulation.Terrain;
using Populous.Simulation.Visibility;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;
using TribeId = Populous.Core.Identity.TribeId;

namespace Populous.Presentation.Effects
{
    /// <summary>
    /// Plays the simulation's cues (plan F10.3, D10): <c>effect.cue</c> events and the looping cue of each status while a unit
    /// has it are looked up in the <see cref="EffectCueCatalogue"/> and each visual goes to its renderer: sprites to the
    /// <see cref="EffectSpritePlayer"/> (moving ones to <see cref="EffectMovingSprites"/>, following the original's per-turn
    /// motions, <see cref="EffectMotion"/>), columns, bolts, swarms and cell decors to <see cref="EffectShapes"/>, lights to
    /// <see cref="EffectLights"/> (they raise the terrain's dynamic light, <see cref="LightBoosts"/>), jolts to <see cref="Jolts"/>
    /// and shakes to <see cref="CameraShake"/>; the shots in flight are drawn by <see cref="EffectShotRenderer"/>. Strips run at 30
    /// frames a second of real time (the 1.5 animation clock). Never touches the simulation. Models, decals and overlays are
    /// drawn by the tasks that need them. No allocation per frame once its quads are made.
    /// </summary>
    public sealed class EffectViewSystem : ISimEventListener, IDisposable, IEffectCueStarter
    {
        /// <summary>Sprite frames a second of real time: the 1.5's animation clock (as the chimney smoke).</summary>
        public const float FramesPerSecond = 30f;

        /// <summary>Most frames one drawn frame advances (the 1.5: 4).</summary>
        public const int MaxStepsPerFrame = 4;

        /// <summary>Longest step in units (8 cells) a shot or moving sprite slides over in one turn; longer ones snap.</summary>
        public const int SlideSnapUnits = 8 * MapMetrics.UnitsPerCell;

        /// <summary>The question mark drawn for a reward without an icon (hfx0-0 sprite 0x420).</summary>
        public const string UnknownIcon = "mana-icon";

        /// <summary>The asset name standing for a reward's icon.</summary>
        public const string RewardIconAsset = "$reward-icon";

        /// <summary>The cue of a weak unit's mark (<see cref="EffectEvents.UnitWeak"/>).</summary>
        public const string WeakCue = "weak";

        // The key its follow sprite is stopped by (statuses use their index, plain cues −1).
        private const int WeakMark = -2;

        private static readonly Unity.Profiling.ProfilerMarker BatchMarker = new Unity.Profiling.ProfilerMarker("Populous.Views.Effects.Batch");

        private readonly EffectCueCatalogue _catalogue;
        private readonly EffectDrawContext _context;
        private uint _soundRandom = 0x9e3779b9u;
        private readonly EffectQuadPool _quads;
        private readonly EffectSpritePlayer _sprites;
        private readonly EffectMovingSprites _moving;
        private readonly EffectShapes _shapes;
        private readonly EffectShotRenderer _shots;
        private readonly EffectLights _lights;
        private readonly List<SimEvent> _pending = new List<SimEvent>();
        private readonly List<TimedSound> _timed = new List<TimedSound>();
        private readonly List<BlastJolt> _jolts = new List<BlastJolt>(4);
        private long _stepTurn = -1;
        private long _animTick = -1;
        private readonly EffectShakes _shakes = new EffectShakes();
        private Cameras.CameraShake _cameraShake;

        /// <summary>A view drawing <paramref name="catalogue"/> with <paramref name="sprites"/>.</summary>
        public EffectViewSystem(EffectCueCatalogue catalogue, EffectSpriteSet sprites, MapGrid grid, TerrainScale scale, Shader shader)
        {
            _catalogue = catalogue ?? new EffectCueCatalogue();
            _quads = new EffectQuadPool(shader);
            _context = new EffectDrawContext(sprites ?? new EffectSpriteSet(), grid, scale, _quads);
            _sprites = new EffectSpritePlayer(_context);
            _moving = new EffectMovingSprites(_context, _sprites);
            _shapes = new EffectShapes(_context);
            _shots = new EffectShotRenderer(_context, _catalogue, _sprites, this);
            _lights = new EffectLights(_context, _shots, _sprites);
        }

        /// <summary>The match's tribe colours for tinted effects (swarms; plan F19.4.5), or null: the classic colours by tribe.</summary>
        public Populous.Data.Appearance.TribePalette Palette
        {
            get => _context.Palette;
            set => _context.Palette = value;
        }

        /// <summary>The style drawn (Original by default, Q9).</summary>
        public EffectStyle Style { get; set; } = EffectStyle.Original;

        /// <summary>Visuals playing.</summary>
        public int ActiveVisuals => _sprites.Count;

        /// <summary>
        /// How far the shakes knock the camera this turn (<see cref="EffectShakes"/>); the camera reads it, read-only
        /// (<see cref="Cameras.PlanetCamera.Shake"/>).
        /// </summary>
        public Cameras.CameraShake CameraShake => _cameraShake;

        /// <summary>
        /// The effects' terrain lights per grid point (row-major, 0 … 31) for the terrain's dynamic light, or null when none
        /// shines; rebuilt every game turn.
        /// </summary>
        public byte[] LightBoosts => _lights.Boosts;

        /// <summary>The blasts' jolts started since <see cref="ClearJolts"/> (the model views bend their objects).</summary>
        public IReadOnlyList<BlastJolt> Jolts => _jolts;

        /// <summary>Where the cues' sounds go (plan F14.3); null = silent.</summary>
        public IEffectSounds Sounds { get; set; }

        /// <summary>The local tribe: a cue with <see cref="EffectCueRecipe.LocalOnly"/> sounds only for it.</summary>
        public TribeId LocalTribe { get; set; }

        /// <summary>The tribe whose fog of war is on screen (plan F13.12 PR D); neutral = all is seen.</summary>
        public TribeId FogViewer { get; set; }

        /// <summary>Cues met that the catalogue does not have (each logged once).</summary>
        public IReadOnlyCollection<string> MissingCues => _context.Reported;

        /// <summary>Shapes playing (columns, bolts, swarms and cell decors; tests).</summary>
        internal int ActiveShapes => _shapes.Count;

        /// <summary>Quads drawn by the last <see cref="Refresh"/> and the draw calls they took (tests and the overlay).</summary>
        internal int QuadsDrawn => _quads.LastDrawn;

        /// <summary>The quad pool drawn at the end of <see cref="Refresh"/> (the chimney smokes take their quads from it too).</summary>
        internal EffectQuadPool Quads => _quads;

        /// <summary>Draw calls of the effects' batch in the last <see cref="Refresh"/>.</summary>
        internal int BatchDrawCalls => _quads.LastDrawCalls;

        /// <summary>Quads made so far (tests: none more once warm).</summary>
        internal int QuadsMade => _quads.Made;

        /// <summary>
        /// The HUD announcer plays the reward cue's sounds: the cue's <c>rewardSounds</c> timeline is then left out.
        /// </summary>
        public bool AnnouncerSounds { get; set; }

        /// <summary>Forgets the jolts handed out.</summary>
        public void ClearJolts() => _jolts.Clear();

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            foreach (SimEvent e in events)
            {
                if (e.Kind == EffectEvents.Cue || e.Kind == EffectEvents.StatusApplied || e.Kind == EffectEvents.StatusExpired
                    || e.Kind == EffectEvents.UnitWeak || e.Kind == EffectEvents.UnitRecovered || e.Kind == EffectEvents.UnitDied)
                {
                    _pending.Add(e);
                }
            }
        }

        /// <summary>
        /// Starts the cues heard since the last call and places every visual for this frame. Lifetimes count game turns; the
        /// strips' frames run on the animation clock (<see cref="FramesPerSecond"/> of real time, <paramref name="now"/> in
        /// seconds; negative = the unscaled clock). <paramref name="alpha"/> is the runner's fraction of the tick in progress:
        /// shots and moving sprites are drawn as the 1.5 does, one turn behind and slid to the current turn, and the units a
        /// sprite follows where their views draw them.
        /// </summary>
        public void Refresh(IWorldView world, in CameraFrame frame, PersonSizing sizing, float unitsPerPixel, float focusDepth, float alpha = 1f,
            double now = -1)
        {
            if (world == null)
            {
                return;
            }

            EffectDrawContext c = _context;
            long animTick = (long)((now < 0 ? Time.unscaledTimeAsDouble : now) * FramesPerSecond);
            int steps = _animTick < 0 ? 0 : (int)Math.Min(Math.Max(0, animTick - _animTick), MaxStepsPerFrame);
            _animTick = animTick;
            c.AnimFrames += steps;
            int ticksPerTurn = Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            long turn = world.Tick / ticksPerTurn;
            c.ViewTurn = turn;
            alpha = Mathf.Clamp01(alpha);
            // world.Tick counts the ticks run. The shots move in a turn's first tick (tick % ticks a turn = 0), so their turn is the one
            // of the last tick run; the moving sprites step here when the turn number changes.
            long shotTurn = Math.Max(0, world.Tick - 1) / ticksPerTurn;
            float shotSlide = ((Math.Max(0, world.Tick - 1) % ticksPerTurn) + alpha) / ticksPerTurn;
            float slide = ((world.Tick % ticksPerTurn) + alpha) / ticksPerTurn;
            c.Alpha = alpha;
            c.TurnTick = shotTurn * ticksPerTurn;
            c.TurnSlide = shotSlide;
            c.ViewSlide = Mathf.Clamp01(slide);
            c.SetCamera(in frame, sizing, unitsPerPixel, focusDepth);
            PieceContent content = world.Definitions.Content;
            if (_timed.Count > 0)
            {
                PlayTimedSounds(Time.unscaledTimeAsDouble);
            }

            foreach (SimEvent e in _pending)
            {
                if (e.Kind == EffectEvents.Cue)
                {
                    StartCue(world, content, content.Tables.Cues.NameOf(EffectEvents.ReadCue(in e)), EffectEvents.ReadEffect(in e), EffectEvents.ReadPoint(in e),
                        EffectEvents.ReadHeight(in e), turn, -1, EffectEvents.ReadParam(in e));
                }
                else if (e.Kind == EffectEvents.UnitDied)
                {
                    // A body on the ground shows no mark: its statuses end without events at its death (UnitHarm).
                    EntityId dead = EffectEvents.ReadUnit(in e);
                    _sprites.StopMarks(dead);
                    StopCueSound(WeakCue, dead);
                }
                else if (e.Kind == EffectEvents.UnitWeak || e.Kind == EffectEvents.UnitRecovered)
                {
                    // The weak's mark over the head, while it lasts.
                    EntityId weak = EffectEvents.ReadUnit(in e);
                    _sprites.StopFollowing(weak, WeakMark);
                    StopCueSound(WeakCue, weak);
                    if (e.Kind == EffectEvents.UnitWeak)
                    {
                        StartCue(world, content, WeakCue, weak, EffectTargets.PositionOf(world, weak, default), 0, turn, WeakMark, 0);
                    }
                }
                else
                {
                    int status = (int)e.B;
                    EntityId unit = EffectEvents.ReadUnit(in e);
                    if ((uint)status >= (uint)content.Statuses.Count || content.Statuses[status].Cue < 0)
                    {
                        continue;
                    }

                    _sprites.StopFollowing(unit, status);
                    StopCueSound(content.Tables.Cues.NameOf(content.Statuses[status].Cue), unit);
                    if (e.Kind == EffectEvents.StatusApplied)
                    {
                        StartCue(world, content, content.Tables.Cues.NameOf(content.Statuses[status].Cue), unit, EffectTargets.PositionOf(world, unit, default), 0,
                            turn, status, 0);
                    }
                }
            }

            _pending.Clear();
            StepTurns(world, turn);
            _sprites.Draw(world, turn, steps, slide);
            _shots.Draw(world, content, shotTurn, shotSlide);
            _shapes.Draw(world, turn);
            _cameraShake = _shakes.OffsetAt(turn);
            using (BatchMarker.Auto())
            {
                _quads.Draw(frame.Position); // every quad placed above, one batch
            }
        }

        /// <summary>
        /// The 1.5's draw place: from last turn's place to this turn's by <paramref name="slide"/>, in cells and height units;
        /// a step longer than <see cref="SlideSnapUnits"/> (a wrap or a jump) is drawn where it ends.
        /// </summary>
        public static Vector3 Slide(int fromX, int fromY, int fromZ, int toX, int toY, int toZ, float slide)
        {
            int dx = toX - fromX;
            int dz = toZ - fromZ;
            if (Math.Abs(dx) > SlideSnapUnits || Math.Abs(dz) > SlideSnapUnits)
            {
                slide = 1f;
            }

            return new Vector3((fromX + (dx * slide)) / MapMetrics.UnitsPerCell, fromY + ((toY - fromY) * slide), (fromZ + (dz * slide)) / MapMetrics.UnitsPerCell);
        }

        /// <summary>
        /// The rise in sprite pixels of frame <paramref name="frame"/> of a lifted sprite (the shield): an eighth of the body
        /// plus curve[frame] / 256 of 7/8 of it.
        /// </summary>
        public static float RaisePixels(int[] curve, int bodyPixels, long frame)
        {
            int step = curve[(int)(frame % curve.Length)];
            return (bodyPixels / 8f) + (step * (bodyPixels * 28 / 32) / 256f);
        }

        /// <summary>An RGBA colour from <c>rrggbbaa</c> hex (white when missing or malformed).</summary>
        public static Color32 ParseColour(string hex)
        {
            if (hex == null || hex.Length != 8 || !uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out uint rgba))
            {
                return new Color32(255, 255, 255, 255);
            }

            return new Color32((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);
        }

        /// <summary>The strip a visual asset names; <c>$reward-icon</c> is the icon of the reward list the cue's param names.</summary>
        public static string AssetFor(PieceContent content, string asset, int param)
        {
            if (asset != RewardIconAsset)
            {
                return asset;
            }

            // The original: the reward's icon in the beam, a question mark when it has none, nothing for mana.
            if (!Populous.Simulation.Triggers.RewardPieces.TryLook(content, param, out RewardLook look))
            {
                return UnknownIcon;
            }

            switch (look.Kind)
            {
                case RewardLookKind.Spell:
                    return SpellIdOf(content, look.Definition) is string id ? "icon-" + id : UnknownIcon;
                case RewardLookKind.Building:
                    // A building's discovery icon (in the original: 0x433 …), named by the building's id.
                    return look.Definition >= 0 && look.Definition < content.BuildingIds.Count ? "icon-building-" + content.BuildingIds[look.Definition] : UnknownIcon;
                case RewardLookKind.Mana:
                    return null;
                default:
                    return UnknownIcon;
            }
        }

        /// <summary>Stops everything.</summary>
        public void Clear()
        {
            _sprites.Clear();
            _pending.Clear();
            _timed.Clear();
            _lights.Clear();
            _moving.Clear();
            _shapes.Clear();
            _shakes.Clear();
            _cameraShake = default;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Clear();
            _quads.Dispose();
        }

        /// <summary>Test view: the cell decors drawn now and their main and decor sprites shown (the swamp's mists and reeds).</summary>
        internal void CountCellDecor(out int decors, out int mains, out int extras) => _shapes.CountDecor(out decors, out mains, out extras);

        /// <summary>
        /// Starts <paramref name="cue"/> on the ground at each of <paramref name="points"/> (the dust of the worship sites going down
        /// or coming up and the splashes of sinking wrecks and scenery, <see cref="Models.ModelPuffs"/>); played from the next
        /// <see cref="Refresh"/>.
        /// </summary>
        public void StartOnGround(IWorldView world, string cue, ReadOnlySpan<WorldCoord> points)
        {
            if (world == null || points.Length == 0)
            {
                return;
            }

            PieceContent content = world.Definitions.Content;
            long turn = world.Tick / Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            foreach (WorldCoord at in points)
            {
                StartCue(world, content, cue, EntityId.None, at, 0, turn, -1, 0);
            }
        }

        /// <summary>
        /// Starts <paramref name="cue"/> once, <paramref name="height"/> units above the ground at <paramref name="at"/>, with
        /// <paramref name="param"/> (a guard post marker's smoke puff and its speed); played from the next <see cref="Refresh"/>.
        /// </summary>
        public void StartAt(IWorldView world, string cue, WorldCoord at, int height, int param)
        {
            if (world == null)
            {
                return;
            }

            long turn = world.Tick / Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            StartCue(world, world.Definitions.Content, cue, EntityId.None, at, height, turn, -1, param);
        }

        /// <inheritdoc />
        void IEffectCueStarter.StartCue(IWorldView world, PieceContent content, string cue, EntityId target, WorldCoord at, int height, long turn, int status,
            int param) => StartCue(world, content, cue, target, at, height, turn, status, param);

        /// <inheritdoc />
        void IEffectCueStarter.PlayCueSound(IWorldView world, EffectCueRecipe recipe, WorldCoord at)
        {
            if (Sounds != null && recipe != null)
            {
                PlaySound(world, recipe, EntityId.None, at, false, 0);
            }
        }

        // The water variant when the cue point is on water (the whirlwind's dust 0x2c), else the sound or one of the
        // alternatives; a chance first. Cue loops are held (sent again each turn); a mark's loop lasts until the mark ends.
        private void PlaySound(IWorldView world, EffectCueRecipe recipe, EntityId target, WorldCoord at, bool held, int param)
        {
            if (recipe.LocalOnly && TribeOf(world, target) != LocalTribe.Raw)
            {
                return;
            }

            if (recipe.RewardSounds != null)
            {
                if (AnnouncerSounds)
                {
                    return; // the HUD announcer plays them in step with its flights
                }

                EffectTimedSound[] sequence = RewardSound(world.Definitions.Content, recipe.RewardSounds, param);
                double start = Time.unscaledTimeAsDouble;
                for (int i = 0; sequence != null && i < sequence.Length; i++)
                {
                    _timed.Add(new TimedSound { At = start + (sequence[i].AtMs / 1000.0), Sound = sequence[i].Sound, At2 = at });
                    if (sequence[i].StopMs > 0)
                    {
                        _timed.Add(new TimedSound { At = start + (sequence[i].StopMs / 1000.0), Sound = sequence[i].Sound, Stop = true });
                    }
                }

                PlayTimedSounds(start);
                return;
            }

            if (recipe.SoundOneIn > 1 && NextSoundRandom() % (uint)recipe.SoundOneIn != 0)
            {
                return;
            }

            string sound = recipe.WaterSound != null && _context.Grid != null && !ShoreLand.IsLandAt(_context.Grid, at) ? recipe.WaterSound
                : recipe.Sounds != null ? recipe.Sounds[(int)(NextSoundRandom() % (uint)recipe.Sounds.Length)] : recipe.Sound;
            if (sound != null)
            {
                Sounds.Play(sound, target, at, TribeId.FromRaw(EffectTargets.OwnerOf(world, target)),
                    (held ? EffectSoundFlags.Held : EffectSoundFlags.None) | (recipe.SoundIfSilent ? EffectSoundFlags.IfSilent : EffectSoundFlags.None));
            }
        }

        // A unit's owner, an effect's beneficiary (the reward's finder), else neutral.
        private static int TribeOf(IWorldView world, EntityId target) =>
            target.Kind == Populous.Core.Identity.EntityKind.Effect && world.Entities.Effects.TryRead(target, out int effect) ? world.Entities.Effects.Read(effect).Beneficiary.Raw
                : EffectTargets.OwnerOf(world, target);

        // The announcement's interface sounds that are due (real time: its frames run at a fixed rate).
        private void PlayTimedSounds(double now)
        {
            for (int i = 0; i < _timed.Count;)
            {
                TimedSound t = _timed[i];
                if (t.At > now || Sounds == null)
                {
                    i++;
                    continue;
                }

                if (t.Stop)
                {
                    Sounds.Stop(t.Sound, EntityId.None);
                }
                else
                {
                    Sounds.Play(t.Sound, EntityId.None, t.At2, LocalTribe, EffectSoundFlags.Interface);
                }

                _timed.RemoveAt(i);
            }
        }

        private struct TimedSound
        {
            public double At;
            public string Sound;
            public WorldCoord At2;
            public bool Stop;
        }

        // The sounds for the reward list's kind (its first reward's look).
        private static EffectTimedSound[] RewardSound(PieceContent content, EffectRewardSounds sounds, int param)
        {
            if (!Populous.Simulation.Triggers.RewardPieces.TryLook(content, param, out RewardLook look))
            {
                return sounds.Other;
            }

            return look.Kind == RewardLookKind.Spell ? sounds.Spell : look.Kind == RewardLookKind.Building ? sounds.Building : sounds.Other;
        }

        // The loop of a mark's cue (the weak's tweets) ends with the mark.
        private void StopCueSound(string cue, EntityId unit)
        {
            if (Sounds == null || cue == null || !_catalogue.TryGet(cue, out EffectCueRecipe recipe))
            {
                return;
            }

            if (recipe.Sound != null)
            {
                Sounds.Stop(recipe.Sound, unit);
            }

            if (recipe.WaterSound != null)
            {
                Sounds.Stop(recipe.WaterSound, unit);
            }

            for (int i = 0; recipe.Sounds != null && i < recipe.Sounds.Length; i++)
            {
                Sounds.Stop(recipe.Sounds[i], unit);
            }
        }

        // Cosmetic xorshift32 for the sound picks (never the match RNG, D6).
        private uint NextSoundRandom()
        {
            uint x = _soundRandom;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _soundRandom = x;
            return x;
        }

        private static string SpellIdOf(PieceContent content, int spell) => spell >= 0 && spell < content.SpellIds.Count ? content.SpellIds[spell] : null;

        private void StartCue(IWorldView world, PieceContent content, string cue, EntityId target, WorldCoord at, int height, long turn, int status, int param)
        {
            if (cue == null)
            {
                return;
            }

            if (!_catalogue.TryGet(cue, out EffectCueRecipe recipe))
            {
                if (_context.FirstReport(cue))
                {
                    Debug.LogWarning("Effects: no recipe for cue \"" + cue + "\"; it draws nothing.");
                }

                return;
            }

            if (Sounds != null)
            {
                PlaySound(world, recipe, target, at, status == -1, param);
            }

            foreach (EffectVisual visual in recipe.Visuals)
            {
                if (visual.Style != EffectStyle.Any && visual.Style != Style)
                {
                    continue;
                }

                switch (visual.Kind)
                {
                    case EffectVisualKind.Shake:
                        if (world.Visibility.ShowsOf(FogViewer, world.Entities.OwnerOf(target), at))
                        {
                            _shakes.Start(visual.Strength, visual.Turns, turn); // F13.12: not for a quake out of sight
                        }

                        continue;
                    case EffectVisualKind.Light:
                        _lights.Start(visual, target, at, height, turn, status);
                        continue;
                    case EffectVisualKind.Jolt:
                        _jolts.Add(new BlastJolt { Centre = at, Rings = param, Strength = visual.Strength, Reach = visual.Radius });
                        continue;
                    case EffectVisualKind.CellDecor:
                    case EffectVisualKind.Bolt:
                    case EffectVisualKind.Swarm:
                        _shapes.Start(world, visual, null, target, at, height, turn, param);
                        continue;
                }

                bool drawn = visual.Kind == EffectVisualKind.Sprite || visual.Kind == EffectVisualKind.Particles || visual.Kind == EffectVisualKind.Orbit
                    || visual.Kind == EffectVisualKind.Ring || visual.Kind == EffectVisualKind.Column;
                if (!drawn || !_sprites.HasRoom)
                {
                    continue;
                }

                StartStrip(world, content, cue, visual, target, at, height, turn, status, param);
            }
        }

        // A visual drawn with a strip: the strip it names (by tribe, on water, on scorched land), then the sprite, burst, orbit,
        // ring or column that shows it.
        private void StartStrip(IWorldView world, PieceContent content, string cue, EffectVisual visual, EntityId target, WorldCoord at, int height, long turn,
            int status, int param)
        {
            EffectDrawContext c = _context;
            string asset = visual.Variants != null ? visual.VariantAt(param) : AssetFor(content, visual.Asset, param); // the level reeds: 0x219 + rand % 12
            if (visual.TribeAssets != null)
            {
                int tribe = visual.TribeFromParam ? param : EffectTargets.OwnerOf(world, target);
                asset = visual.TribeAssets[(uint)tribe < (uint)visual.TribeAssets.Length ? tribe : 0]; // one tinted strip a tribe (the shield's tribe colour)
            }

            if (visual.WaterSprite != null && c.Grid != null && !ShoreLand.IsLandAt(c.Grid, at))
            {
                asset = visual.WaterSprite; // the whirlwind's spray (in the original: variant 5 on water)
            }
            else if (visual.ScorchedSprite != null && world.ScorchedLand != null && c.Grid != null
                && world.ScorchedLand.ValueAt(c.Grid.Metrics.CellOf(at)) >= visual.ScorchedFrom)
            {
                asset = visual.ScorchedSprite; // byte +6 from 0x80 only on scorched land: variant −2
            }

            if (asset == null)
            {
                return; // a mana reward shows no icon
            }

            if (!c.Sprites.TryGet(asset, out EffectStrip strip) && !(asset != visual.Asset && c.Sprites.TryGet(UnknownIcon, out strip)))
            {
                if (c.FirstReport(cue + "/" + asset))
                {
                    Debug.LogWarning("Effects: cue \"" + cue + "\" names the strip \"" + asset + "\", which was not imported.");
                }

                return;
            }

            EffectStrip then = null;
            if (visual.Then != null && !c.Sprites.TryGet(visual.Then, out then) && c.FirstReport(cue + "/" + visual.Then))
            {
                Debug.LogWarning("Effects: cue \"" + cue + "\" names the strip \"" + visual.Then + "\", which was not imported.");
            }

            int lift = EffectTargets.LiftOf(world, c, target, at, 0);
            int altitude = visual.Absolute ? height + visual.Height : c.Ground.HeightAt(at) + lift + height + visual.Height;
            switch (visual.Kind)
            {
                case EffectVisualKind.Particles:
                    _moving.Burst(visual, strip, then, at, altitude, turn, param);
                    return;
                case EffectVisualKind.Orbit:
                    _moving.Orbit(visual, strip, at, altitude, turn);
                    return;
                case EffectVisualKind.Ring:
                    _moving.Ring(visual, strip, at, altitude, turn);
                    return;
                case EffectVisualKind.Column:
                    _shapes.Start(world, visual, strip, target, at, height, turn, param);
                    return;
                default:
                    _sprites.StartStill(visual, strip, then, target, at, height, lift, turn, status, param);
                    return;
            }
        }

        // The per-turn motions, stages, trails and lights (at most 8 turns caught up at once).
        private void StepTurns(IWorldView world, long turn)
        {
            if (_stepTurn < 0 || turn < _stepTurn)
            {
                _stepTurn = turn;
                return;
            }

            int turns = (int)Math.Min(8, turn - _stepTurn);
            _stepTurn = turn;
            for (int t = 0; t < turns; t++)
            {
                _moving.StepTurn(turn - turns + t + 1);
            }

            _moving.ForgetIdleCentres();
            for (int t = 0; t < turns; t++)
            {
                _shapes.StepAll(world);
            }

            if (turns > 0 || _lights.Changed)
            {
                _lights.Rebuild(world, turn);
            }
        }
    }
}
