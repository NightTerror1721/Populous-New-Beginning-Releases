using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Movement;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// The one damage and death path (plan F10.5, D16): spells now, combat in F11. A spell shield stops damage that is not forced,
    /// toughness divides it (bloodlust); damage is capped by health and kills at 0; a
    /// killed unit leaves its building first, loses its order, selection and statuses and lies dying for its death's turns
    /// (<see cref="UnitDeathSystem"/>), then is released. Ghosts are deleted at once instead of dying.
    /// </summary>
    public sealed class UnitHarm
    {
        private readonly World _world;

        internal UnitHarm(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>The death used when a source names none: the first death of the content, or −1 (instant).</summary>
        public int DefaultDeath => _world.Definitions.Content.DeathTurns.Count > 0 ? 0 : -1;

        /// <summary>
        /// A dying unit whose death is thrown (<see cref="Data.Definitions.DeathDefinition.Thrown"/>): blasts still push its body.
        /// </summary>
        public bool IsThrownBody(EntityId unit)
        {
            if (!_world.Entities.Units.IsAlive(unit) || _world.Entities.Units.IsDestroyRequested(unit))
            {
                return false;
            }

            return _world.Definitions.Content.IsThrownDying(in _world.Entities.Units.Get(unit));
        }

        /// <summary>True when the unit can be harmed (alive, not dying, not about to be released).</summary>
        public bool IsHarmable(EntityId unit) =>
            _world.Entities.Units.IsAlive(unit) && !_world.Entities.Units.IsDestroyRequested(unit) && _world.Entities.Units.Get(unit).Life != UnitLife.Dying;

        /// <summary>Takes <paramref name="amount"/> of health; kills at 0. False when nothing happened.</summary>
        public bool Damage(EntityId unit, int amount, in DamageSource source)
        {
            if (amount <= 0 || !IsHarmable(unit))
            {
                return false;
            }

            ref UnitData data = ref _world.Entities.Units.Get(unit);
            if (IsDeathPending(in data))
            {
                return Kill(unit, in source); // already lifeless in the air: the last to harm it is its killer
            }

            if (!source.Forced && data.Statuses.Has(StatusModifierKind.SpellShield))
            {
                return false;
            }

            if (data.Statuses.Has(StatusModifierKind.Toughness))
            {
                amount = (int)((long)amount * 100 / Math.Max(1, _world.Statuses.Percent(in data, StatusModifierKind.Toughness)));
                if (amount <= 0)
                {
                    return false;
                }
            }

            int taken = Math.Min(amount, data.Health);
            data.Health -= taken;
            WorldCoord at = data.Transform.Position;
            long packed = ((long)at.RawX << 32) | (uint)at.RawZ;
            _world.Events?.Emit(new SimEvent(_world.Tick, EffectEvents.UnitDamaged, (long)unit.Raw, taken, source.Tribe.Raw, packed));
            if (data.Health <= 0 && !NoLifeCheck(unit))
            {
                Kill(unit, in source);
            }

            return true;
        }

        /// <summary>
        /// Takes <paramref name="amount"/> of health with no death test, no shield and no toughness (a flying hunter low on
        /// health explodes on its own turn); never below 0.
        /// </summary>
        internal void Wound(EntityId unit, int amount)
        {
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            data.Health -= Math.Min(Math.Max(0, amount), data.Health);
        }

        /// <summary>Sets the unit's health with no death test (a flying hunter kept invulnerable, a defeated tribe's hunter).</summary>
        internal void SetHealth(EntityId unit, int health)
        {
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            data.Health = Math.Max(0, health);
            if (data.Health > 0 && data.Life == UnitLife.DeathPending)
            {
                LifeMachine.Revive(ref data); // health back while it flies: no death where it lands
            }
        }

        /// <summary>
        /// Kills the unit with the source's death. False when it cannot be harmed. A flying hunter never dies as a person: it is left
        /// no health and explodes on its own turn (<see cref="NoLifeCheck"/>).
        /// </summary>
        public bool Kill(EntityId unit, in DamageSource source)
        {
            if (IsHarmable(unit) && NoLifeCheck(unit))
            {
                _world.Entities.Units.Get(unit).Health = 0;
                return true;
            }

            return Kill(unit, in source, false);
        }

        public bool NoLifeCheck(EntityId unit) => _world.Hunters.IsHunter(unit);

        // pending: a death put off in the air, the body now back on its feet (KillPending).
        private bool Kill(EntityId unit, in DamageSource source, bool pending)
        {
            if (!IsHarmable(unit))
            {
                return false;
            }

            ref UnitData data = ref _world.Entities.Units.Get(unit);
            Pieces.PieceContent content = _world.Definitions.Content;
            int death = source.Death >= 0 && source.Death < content.DeathTurns.Count ? source.Death : DefaultDeath;
            bool ghost = data.Statuses.Has(StatusModifierKind.Ghost);
            if (!ghost && data.Movement.HasLostControl && (death < 0 || !content.DeathThrown[death]))
            {
                // No life → state 3 only while not off its feet. Knocked flying it flies on, and dies where it lands once it
                // gets control back (UnitDeathSystem).
                data.Health = 0;
                LifeMachine.PutOff(ref data, death, source.Tribe);
                return true;
            }

            // A lifeless body getting control back in the sea enters state 2 first, whose TF 2 keeps its soul from going
            // straight up.
            death = Afloat(unit, in data, death, pending);
            _world.Statuses.RestoreOwnerAtDeath(unit);
            data = ref _world.Entities.Units.Get(unit);
            Disarm(unit, ref data);
            data = ref _world.Entities.Units.Get(unit);
            _world.Selection.Forget(ref data); // the dead leave their groups
            if (data.InBuilding)
            {
                // Killed inside (a tower's guard on its post): the body is back on the map where it was, in the units index,
                // so its death can move it to the ground (UnitDeathSystem) and release it like any other.
                _world.Rosters.Remove(data.Inside.Index, Buildings.RosterKind.Occupants, unit);
                _world.Entities.TakeUnitOut(unit, data.Transform.Position, data.Transform.Altitude, _world.Tick);
                data = ref _world.Entities.Units.Get(unit);
            }

            data.Health = 0;
            LifeMachine.Credit(ref data, source.Tribe);
            data.Statuses = default;
            data.Weak = false; // a body shows no mark
            int turns = death >= 0 && !ghost ? _world.Definitions.Content.DeathTurns[death] : 0;
            if (_world.Definitions.Unit(data.Definition).Role == Data.Definitions.UnitRole.Shaman && !ghost)
            {
                // her death counts when the body's state 3 has run out (UnitDeathSystem), at once without a body.
                if (turns > 0)
                {
                    _world.ShamanLife.OnKilled(unit, data.Owner, source.Tribe, data.Definition);
                }
                else
                {
                    _world.ShamanLife.OnDied(data.Owner, source.Tribe, data.Definition);
                }

                data = ref _world.Entities.Units.Get(unit);
            }
            _world.Events?.Emit(new SimEvent(_world.Tick, EffectEvents.UnitDied, (long)unit.Raw, death, source.Tribe.Raw,
                EffectEvents.DiedDetail(data.Definition.Value, data.Owner)));
            if (turns <= 0)
            {
                // A ghost is unmade with 0x22; an instant death cries at once.
                DeathSound(unit, in data, ghost);
                data = ref _world.Entities.Units.Get(unit);
                _world.Entities.RequestDestroy(unit);
                return true;
            }

            LifeMachine.BeginDying(ref data, death, turns, source.Tribe, _world.Tick, death >= 0 && content.DeathPoseDelay[death] > 0);
            if (content.IsSoul(in data))
            {
                DeathSound(unit, in data, false); // straight to state 3; the electrocuted, burnt, drowned … cry when they get there
                data = ref _world.Entities.Units.Get(unit);
            }

            BecameSoul(unit, ref data);
            return true;
        }

        /// <summary>
        /// True while <paramref name="unit"/> has no life left but was knocked off its feet, so it has not died yet.
        /// </summary>
        public static bool IsDeathPending(in UnitData unit) => unit.Life == UnitLife.DeathPending;

        /// <summary>Kills a unit whose death was put off while it flew, now that it has control back.</summary>
        internal void KillPending(EntityId unit)
        {
            ref UnitData data = ref _world.Entities.Units.Get(unit);
            Kill(unit, new DamageSource(data.Killer, EntityId.None, LifeMachine.DeathOf(in data)), true);
        }

        /// <summary>
        /// <paramref name="death"/>, or the death it names to begin instead
        /// (<see cref="Data.Definitions.DeathDefinition.Afloat"/>) when the unit is wild or stands at or under a point that is
        /// not land (the soul), on its feet and not <paramref name="drowning"/>.
        /// </summary>
        internal int Afloat(EntityId unit, in UnitData data, int death, bool drowning = false)
        {
            Pieces.PieceContent content = _world.Definitions.Content;
            int afloat = death >= 0 && death < content.DeathAfloat.Count ? content.DeathAfloat[death] : -1;
            if (afloat < 0)
            {
                return death;
            }

            if (_world.Definitions.Unit(data.Definition).Role == Data.Definitions.UnitRole.Wild)
            {
                return afloat;
            }

            if (drowning || data.Movement.HasLostControl)
            {
                return death; // not while it drowns (TF 2) nor while off its feet
            }

            WorldCoord at = data.Transform.Position;
            bool underGround = data.Transform.Altitude <= new Terrain.TerrainSampler(_world.Map).HeightAt(at);
            return underGround && !Terrain.ShoreLand.IsLandAt(_world.Map, at) ? afloat : death;
        }

        /// <summary>
        /// Its soul begins (the soul thing copies only its place, owner, model, heading and wood): the smoke trail and the push
        /// go with the person.
        /// </summary>
        internal void BecameSoul(EntityId unit, ref UnitData data)
        {
            BecameSoul(unit, ref data, false);
        }

        /// <summary>
        /// As <see cref="BecameSoul(EntityId, ref UnitData)"/>; <paramref name="cry"/> when the person has just reached state 3
        /// from a death before it (not at the strike).
        /// </summary>
        internal void BecameSoul(EntityId unit, ref UnitData data, bool cry)
        {
            if (cry && _world.Definitions.Content.IsSoul(in data))
            {
                DeathSound(unit, in data, false);
                data = ref _world.Entities.Units.Get(unit);
            }

            if (!_world.Definitions.Content.IsSoul(in data))
            {
                return;
            }

            data.SmokeTurns = 0;
            if (data.Movement.IsOffFeet)
            {
                // A thrown body (the electrocuted) still rolling at its state 3: the soul stays where it was, without the roll.
                Populous.Simulation.Movement.BodyMachine.Still(ref data.Movement, _world.Tick); // Falls drops it: no longer harmable
            }
        }

        // v_die, or the shaman's own / other cry; a ghost's 0x22 and flash.
        private void DeathSound(EntityId unit, in UnitData data, bool ghost)
        {
            if (ghost)
            {
                PersonSoundCues.EmitGhostDeath(_world, unit);
                return;
            }

            PersonSoundCues sounds = _world.Definitions.Content.PersonSounds;
            PersonSoundCues.Emit(_world, _world.Definitions.Unit(data.Definition).Role == Data.Definitions.UnitRole.Shaman ? sounds.ShamanDeath : sounds.Death, unit);
        }

        // Out of its building, no activity, no order, no route, not selected. It keeps its command groups: the original clears
        // their bits only when a group is assigned, so whoever flees, burns or flies is still in them after.
        internal void Disarm(EntityId unit, ref UnitData data)
        {
            ActivityContext c = ActivityContext.For(_world, unit, _world.Tick, _world.Events);
            ActivityMachine.End(in c, ref data, ActivityExit.Replaced);
            data = ref _world.Entities.Units.Get(unit);
            _world.OrderQueues.Clear(unit.Index);
            if (data.Inside.IsNone)
            {
                MovementOrders.Stop(_world, unit, _world.Tick);
            }

            data = ref _world.Entities.Units.Get(unit);
            _world.Selection.Deselect(ref data);
        }
    }
}
