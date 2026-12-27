using System.Collections.Generic;
using Populous.Core.Hashing;
using Populous.Core.Identity;
using Populous.Core.Serialization;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Movement;
using Populous.Simulation.Pieces;
using Populous.Simulation.Saving;
using Populous.Simulation.Terrain;
using Populous.Simulation.Units;

namespace Populous.Simulation.Hazards
{
    /// <summary>
    /// People knocked off their feet, from the push to the landing (the lost-control branch, the same for every push: blasts,
    /// shots, the angel's throw, the whirlwind's). Every push of a person records it (<see cref="Launch"/>,
    /// <see cref="MoverPush"/>); each turn in the air its flight sound (a shaman always, a person while going up at 91 or
    /// more); when it comes down (<see cref="BodyFlags.Landed"/>, its vertical speed then), whoever pushed it, on land at −100
    /// or faster the fall damage (700, forced through the shield) at −200 or faster, then alive the landing sound (9, shaman
    /// 0x1b, none for the wild); the landing effect (effect 3, smoke) wherever it comes down. Numbers from
    /// <see cref="LaunchRules"/>, or the whirlwind's own <see cref="FallRule"/>. Hashed.
    /// </summary>
    public sealed class Falls : IStateHashable
    {
        /// <summary>A person's flight sound each turn in the air (the original sound 0xc4, 1.5 0xc9).</summary>
        public const string FlightCue = "fall-flight";

        /// <summary>A shaman's flight sound each turn in the air (0x89 for another tribe's, F14).</summary>
        public const string ShamanFlightCue = "fall-flight-shaman";

        /// <summary>A person's landing sound (the original 9).</summary>
        public const string LandCue = "fall-land";

        /// <summary>A shaman's landing sound.</summary>
        public const string ShamanLandCue = "fall-land-shaman";

        /// <summary>The effect where a person comes down (smoke).</summary>
        public const string LandEffect = "smoke";

        /// <summary>
        /// Room made when the match starts for the units in the air [P]: five whirlwinds over a crowd stay well under it, so the list never
        /// grows (allocates) during play; past it, it grows once.
        /// </summary>
        public const int InitialCapacity = 128;

        private readonly World _world;
        private readonly List<Fall> _falling = new List<Fall>(InitialCapacity);

        internal Falls(World world)
        {
            _world = world;
        }

        /// <summary>Units knocked off their feet.</summary>
        public int Count => _falling.Count;

        /// <summary>True when <paramref name="unit"/> is recorded.</summary>
        public bool IsFalling(EntityId unit) => IndexOf(unit) >= 0;

        /// <summary>
        /// Records a person knocked off its feet with the launch rules (kept as it is when it is already recorded), the fall's
        /// damage credited to nobody.
        /// </summary>
        public void Launch(EntityId unit)
        {
            if (IndexOf(unit) < 0)
            {
                _falling.Add(new Fall
                {
                    Unit = unit, Damage = _world.Definitions.Source.Behaviour.Launch.FallDamage,
                    Source = new DamageSource(TribeId.Neutral, EntityId.None, -1, forced: true), Rule = DefaultRule(), Generic = true,
                });
            }
        }

        /// <summary>Credits the fall of <paramref name="unit"/>, launched with the generic rule, to <paramref name="source"/>'s tribe (the pusher).</summary>
        public void Credit(EntityId unit, in DamageSource source)
        {
            int i = IndexOf(unit);
            if (i >= 0 && _falling[i].Generic)
            {
                Fall fall = _falling[i];
                fall.Source = new DamageSource(source.Tribe, source.By, fall.Source.Death, forced: true);
                _falling[i] = fall;
            }
        }

        /// <summary>Records a unit thrown up with its own landing rule (the whirlwind's), in place of any record it had.</summary>
        public void Add(EntityId unit, int damage, in DamageSource source, in FallRule rule)
        {
            Fall fall = new Fall { Unit = unit, Damage = damage, Source = source, Rule = rule };
            int i = IndexOf(unit);
            if (i >= 0)
            {
                _falling[i] = fall;
            }
            else
            {
                _falling.Add(fall);
            }
        }

        /// <summary>The generic rule: the launch rules' numbers, the cues of <see cref="FlightCue"/> … and the effect <see cref="LandEffect"/>.</summary>
        public FallRule DefaultRule()
        {
            LaunchRules rules = _world.Definitions.Source.Behaviour.Launch;
            PieceContent content = _world.Definitions.Content;
            return new FallRule
            {
                MinFallSpeed = rules.FallDamageSpeed,
                LandMinSpeed = rules.LandSoundSpeed,
                SilentWild = true,
                FlightCue = CueOf(content, FlightCue),
                ShamanFlightCue = CueOf(content, ShamanFlightCue),
                FlightMinUp = rules.FlightSoundUp,
                LandCue = CueOf(content, LandCue),
                ShamanLandCue = CueOf(content, ShamanLandCue),
                LandEffect = content.TryFindEffect(LandEffect, out int effect) ? effect : -1,
            };
        }

        /// <summary>Drops the record of <paramref name="unit"/> (caught again before it landed).</summary>
        internal void Forget(EntityId unit)
        {
            for (int i = _falling.Count - 1; i >= 0; i--)
            {
                if (_falling[i].Unit == unit)
                {
                    _falling.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// One tick: each fallen person on its own turn (finding C): the flying sound, the landed land, the ones back on their feet
        /// are dropped.
        /// </summary>
        internal void Advance(long tick)
        {
            int ticksPerTurn = _world.ActivityTicksPerTurn;
            for (int i = 0; i < _falling.Count;)
            {
                Fall fall = _falling[i];
                if (!_world.Harm.IsHarmable(fall.Unit) || !_world.Movers.TryGet(fall.Unit, out IMoverPool pool, out int slot))
                {
                    _falling.RemoveAt(i);
                    continue;
                }

                if (!Behaviours.UnitTurn.IsTurnTick(tick, _world.Entities.Units.Get(fall.Unit).TurnSeed, ticksPerTurn))
                {
                    i++;
                    continue;
                }

                ref MoverState m = ref pool.Mover(slot);
                if (BodyMachine.TakeLanding(ref m))
                {
                    // Every coming down while off its feet is a landing: the record stays while it has lost control (a bounce
                    // off a slope, a push again before this turn).
                    Land(in fall, m.LandVy);
                    fall.Screamed = false;
                    _falling[i] = fall;
                    if (!_world.Harm.IsHarmable(fall.Unit) || !_world.Movers.TryGet(fall.Unit, out pool, out slot))
                    {
                        _falling.RemoveAt(i);
                        continue;
                    }

                    m = ref pool.Mover(slot);
                }

                if (!m.HasLostControl)
                {
                    _falling.RemoveAt(i); // back on its feet without coming down from the air, or caught
                    continue;
                }

                if (m.Body == BodyState.Airborne && !fall.Screamed)
                {
                    fall.Screamed = true;
                    _falling[i] = fall;
                    Fly(in fall, m.PushY);
                }

                i++;
            }
        }

        private int IndexOf(EntityId unit)
        {
            for (int i = 0; i < _falling.Count; i++)
            {
                if (_falling[i].Unit == unit)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int CueOf(PieceContent content, string name) => content.Tables.Cues.TryGet(name, out int cue) ? cue : -1;

        // Taking off (landing clears it): a shaman's sound, a person's when it goes up at FlightMinUp or more at that moment.
        // More hits while airborne scream no more.
        private void Fly(in Fall fall, int vy)
        {
            ref UnitData unit = ref _world.Entities.Units.Get(fall.Unit);
            bool shaman = _world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman;
            int cue = shaman ? fall.Rule.ShamanFlightCue : fall.Rule.FlightCue;
            if (cue >= 0 && (shaman || vy >= fall.Rule.FlightMinUp))
            {
                _world.EffectServices.Cue(fall.Unit, cue, unit.Transform.Position); // on the person: its own or enemy voice
            }
        }

        // Landing: on land coming down at LandMinSpeed or faster: at MinFallSpeed or faster the fall damage (forced); alive,
        // the landing sound (shaman 0x1b, others 9, none for the wild when SilentWild); the land effect (smoke, effect 3) on
        // land and water. The person acts again.
        private void Land(in Fall fall, int vy)
        {
            ref UnitData unit = ref _world.Entities.Units.Get(fall.Unit);
            unit.Activity.SleepUntilTurn = 0;
            WorldCoord at = unit.Transform.Position;
            if (new TerrainSampler(_world.Map).HeightAt(at) > 0 && vy <= -fall.Rule.LandMinSpeed)
            {
                if (vy <= -fall.Rule.MinFallSpeed)
                {
                    _world.Harm.Damage(fall.Unit, fall.Damage, in fall.Source);
                }

                if (_world.Harm.IsHarmable(fall.Unit))
                {
                    UnitRole role = _world.Definitions.Unit(_world.Entities.Units.Get(fall.Unit).Definition).Role;
                    int cue = role == UnitRole.Shaman ? fall.Rule.ShamanLandCue : fall.Rule.LandCue;
                    if (cue >= 0 && (role != UnitRole.Wild || !fall.Rule.SilentWild))
                    {
                        _world.EffectServices.Cue(fall.Unit, cue, at);
                    }
                }
            }

            if (fall.Rule.LandEffect >= 0)
            {
                _world.EffectServices.Spawner.Spawn(fall.Rule.LandEffect, new EffectSpawn { Owner = fall.Source.Tribe, Target = at });
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_falling.Count);
            foreach (Fall fall in _falling)
            {
                hasher.Add(fall.Unit.Raw);
                hasher.Add(fall.Damage);
                hasher.Add(fall.Source.Tribe.Raw | (fall.Generic ? 1u << 8 : 0u));
                hasher.Add(fall.Source.By.Raw);
                hasher.Add(fall.Source.Death);
                hasher.Add(fall.Source.Forced);
                fall.Rule.AppendTo(ref hasher);
            }
        }

        private struct Fall
        {
            public EntityId Unit;
            public int Damage;
            public DamageSource Source;
            public FallRule Rule;
            public bool Generic;

            // Screamed this launch. Only decides a cue, so it stays out of the state hash.
            public bool Screamed;

            /// <summary>Writes every field, in declaration order (plan F17.3; add new fields here and in <see cref="ReadState"/>).</summary>
            internal readonly void WriteState(StateWriter writer)
            {
                writer.Add(Unit);
                writer.Add(Damage);
                writer.Add(Source);
                Rule.WriteState(writer);
                writer.Add(Generic);
                writer.Add(Screamed);
            }

            /// <summary>Reads what <see cref="WriteState"/> wrote.</summary>
            internal void ReadState(StateReader reader)
            {
                Unit = reader.ReadEntityId();
                Damage = reader.ReadInt();
                Source = reader.ReadDamageSource();
                Rule.ReadState(reader);
                Generic = reader.ReadBool();
                Screamed = reader.ReadBool();
            }
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(_falling.Count);
            for (int i = 0; i < _falling.Count; i++)
            {
                _falling[i].WriteState(writer);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            _falling.Clear();
            int fallingCount = reader.ReadCount(1 << 20);
            for (int i = 0; i < fallingCount; i++)
            {
                var item = default(Fall);
                item.ReadState(reader);
                _falling.Add(item);
            }
        }
    }
}
