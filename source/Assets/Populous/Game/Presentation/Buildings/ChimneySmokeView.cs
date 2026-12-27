using System;
using System.Collections.Generic;
using Populous.Assets;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Presentation.Entities;
using Populous.Presentation.People;
using Populous.Presentation.Terrain;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using UnityEngine;
using EntityId = Populous.Core.Identity.EntityId;

namespace Populous.Presentation.Buildings
{
    /// <summary>
    /// Chimney smoke as the original draws it: only over the local player's huts and towers with people inside, a stationary
    /// 16-frame hfx0-0 strip (32 × 64, its foot on the attach point <see cref="BuildingDefinition.SmokePoint"/> of the
    /// footprint of the look's choice drawn, moved by the owner's model offset, <see cref="BuildingDefinition.AttachOffsets"/>)
    /// at the 1.5's animation rate (<see cref="ChimneySmokeRules.FramesPerSecond"/> of real time) — steady when full, puffing
    /// on and off by turns when partly full (<see cref="ChimneyPuff"/>). Sized like the people's sprites. View only (its own
    /// random numbers).
    /// </summary>
    public sealed class ChimneySmokeView : IDisposable
    {
        /// <summary>Resources folder of the smoke sprites (Populous &gt; Import &gt; Info popup sprites).</summary>
        public const string SpriteFolder = "Fx/Smoke/";

        private readonly ChimneySmokeRules _rules;
        private readonly TerrainScale _scale;
        private readonly Populous.Presentation.Effects.EffectQuadPool _quads;
        private readonly Texture2D[] _full;
        private readonly Texture2D[] _puff;
        private readonly Dictionary<EntityId, Smoke> _smokes = new Dictionary<EntityId, Smoke>();
        private readonly List<EntityId> _gone = new List<EntityId>();
        private readonly System.Random _random = new System.Random(0x5307);
        private long _turn = -1;
        private long _animTick = -1;

        /// <summary>
        /// A view with <paramref name="rules"/>, its smokes drawn in the batch of <paramref name="effects"/>, so they blend in
        /// distance order with the effects' sprites: refresh it before the effects each frame.
        /// </summary>
        public ChimneySmokeView(ChimneySmokeRules rules, TerrainScale scale, Populous.Presentation.Effects.EffectViewSystem effects,
            IGameSprites sprites)
        {
            _rules = rules ?? new ChimneySmokeRules();
            _scale = scale;
            _quads = (effects ?? throw new ArgumentNullException(nameof(effects))).Quads;
            _full = Load(sprites, _rules.FullStrip);
            _puff = Load(sprites, _rules.PuffStrip);
        }

        /// <summary>Smokes showing (tests and the debug panel).</summary>
        public int Count => _smokes.Count;

        /// <summary>
        /// One frame at <paramref name="now"/> seconds of real time: steps every chimney once per new turn, advances the
        /// sprites on the animation clock and places the sprites of <paramref name="tribe"/>'s smoking buildings for
        /// <paramref name="frame"/>, sized as people with <paramref name="sizing"/> (<paramref name="unitsPerPixel"/>), on the
        /// chimney of the model each building shows.
        /// </summary>
        public void Refresh(IWorldView world, TribeId tribe, in CameraFrame frame, PersonSizing sizing, float unitsPerPixel, float focusDepth,
            double now)
        {
            if (world == null || _full == null || _puff == null)
            {
                return;
            }

            long turn = world.Tick / Math.Max(1, world.Definitions.Converter.TicksPerUnit);
            bool newTurn = turn != _turn;
            _turn = turn;
            long animTick = (long)(now * _rules.FramesPerSecond);
            int steps = _animTick < 0 ? 0 : (int)Math.Min(Math.Max(0, animTick - _animTick), _rules.MaxStepsPerFrame);
            _animTick = animTick;
            Survey(world, tribe);
            foreach (KeyValuePair<EntityId, Smoke> pair in _smokes)
            {
                Smoke smoke = pair.Value;
                if (newTurn)
                {
                    smoke.Puff.Step(turn, _rules, _random);
                }

                smoke.Puff.Animate(steps, _rules);

                Show(smoke.Main, smoke.Puff.Shown, (smoke.Puff.Full ? _full : _puff)[smoke.Puff.Frame % _rules.Frames], smoke.Foot, frame, sizing,
                    unitsPerPixel, focusDepth, _scale);
                Show(smoke.Extra, smoke.Puff.ExtraLife > 0, _puff[smoke.Puff.ExtraFrame % _rules.Frames], smoke.Foot, frame, sizing, unitsPerPixel,
                    focusDepth, _scale);
            }
        }

        /// <summary>Removes every smoke (a new match).</summary>
        public void Clear()
        {
            foreach (Smoke smoke in _smokes.Values)
            {
                Release(smoke);
            }

            _smokes.Clear();
            _turn = -1;
            _animTick = -1;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Clear(); // the quads go back to the effects' pool, which draws and owns them
        }

        // Which buildings smoke and how (checked every turn here; the original checks every 32 turns and at once on going in
        // or out, which a turn-by-turn check matches in what shows).
        private void Survey(IWorldView world, TribeId tribe)
        {
            _gone.Clear();
            foreach (KeyValuePair<EntityId, Smoke> pair in _smokes)
            {
                pair.Value.Seen = false;
            }

            var buildings = world.Entities.Buildings;
            for (int slot = 0; slot < buildings.HighWater; slot++)
            {
                if (!buildings.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly BuildingData building = ref buildings.Read(slot);
                BuildingStats stats = world.Definitions.Building(building.Definition);
                int inside = building.Phase == BuildingPhase.Active ? world.Rosters.Count(slot, RosterKind.Occupants) : 0;
                if (building.Owner != tribe || inside == 0 || (stats.Definition.Roles & (BuildingRoles.Housing | BuildingRoles.Garrison)) == 0)
                {
                    continue;
                }

                bool full = inside >= stats.Room;
                EntityId id = buildings.IdAt(slot);
                if (_smokes.TryGetValue(id, out Smoke smoke))
                {
                    smoke.Seen = true;
                    if (smoke.Puff.Full != full)
                    {
                        smoke.Puff = ChimneyPuff.Start(full, _rules);
                    }
                }
                else
                {
                    smoke = new Smoke { Seen = true, Puff = ChimneyPuff.Start(full, _rules), Main = Take(), Extra = Take() };
                    _smokes[id] = smoke;
                }

                smoke.Foot = Foot(world, in building, stats); // again each time: an upgraded hut smokes from its new level
            }

            foreach (KeyValuePair<EntityId, Smoke> pair in _smokes)
            {
                if (!pair.Value.Seen)
                {
                    _gone.Add(pair.Key);
                }
            }

            foreach (EntityId id in _gone)
            {
                Release(_smokes[id]);
                _smokes.Remove(id);
            }
        }

        // The chimney: attach point SmokePoint of the shape of the model the building shows; x, z from the anchor cell's centre
        // and its height.
        private static Vector3 Foot(IWorldView world, in BuildingData building, BuildingStats stats)
        {
            BuildingPoints.TryAttach(world.Definitions, world.Map.Metrics, in building, stats.Definition.SmokePoint, out WorldCoord at, out int height);
            return new Vector3(at.UnitsX / (float)MapMetrics.UnitsPerCell, building.Transform.Altitude + height,
                at.UnitsZ / (float)MapMetrics.UnitsPerCell);
        }

        private Texture2D[] Load(IGameSprites sprites, string strip)
        {
            var frames = new Texture2D[Math.Max(1, _rules.Frames)];
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = sprites.Texture(SpriteFolder + FrameName(strip, i));
                if (frames[i] == null)
                {
                    return null;
                }
            }

            return frames;
        }

        /// <summary>The sprite name of frame <paramref name="frame"/> of a smoke strip ("smoke-full-03"), as the importer writes it.</summary>
        public static string FrameName(string strip, int frame) =>
            strip + "-" + frame.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);

        private Populous.Presentation.Effects.EffectQuad Take() => _quads.Take();

        private void Release(Smoke smoke)
        {
            _quads.Give(smoke.Main);
            _quads.Give(smoke.Extra);
        }

        // One camera-facing smoke sprite, its foot on the point (bottom at the point, centred).
        private static void Show(Populous.Presentation.Effects.EffectQuad quad, bool shown, Texture2D texture, Vector3 foot, in CameraFrame frame,
            PersonSizing sizing, float unitsPerPixel, float focusDepth, TerrainScale scale)
        {
            if (!shown || texture == null)
            {
                quad.Hide();
                return;
            }

            Vector2 cells = frame.NearestCopy(new Vector2(foot.x, foot.z));
            var at = new Vector3(cells.x, scale.HeightToUnits((int)foot.y), cells.y);
            float size = PersonSizingShader.ScaleAt(sizing, PersonBillboard.FootDepth(at, frame), focusDepth);
            Vector3 bent = frame.Bend(at);
            var rect = new Vector4(-texture.width * 0.5f * unitsPerPixel, 0f, texture.width * unitsPerPixel, texture.height * unitsPerPixel);
            quad.ShowBillboard(texture, bent, in frame, rect, size, new Color32(255, 255, 255, 255), 0f);
        }

        private sealed class Smoke
        {
            public bool Seen;
            public ChimneyPuff Puff;
            public Vector3 Foot; // x, z in cells; y = altitude in height units
            public Populous.Presentation.Effects.EffectQuad Main;
            public Populous.Presentation.Effects.EffectQuad Extra;
        }
    }
}
