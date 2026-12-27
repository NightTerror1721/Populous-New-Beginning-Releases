using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Input.Controls;
using Populous.Input.Players;
using Populous.Simulation;
using Populous.Simulation.Buildings;
using Populous.Simulation.Commands;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;

namespace Populous.Input.Spells
{
    /// <summary>
    /// A right click or Esc leaves it. A right click on a button switches the spell's charging (in the original: packets 0x56 /
    /// 0x74 / 0x75 as a <see cref="SetSpellChargingCommand"/>). Reads the world only to decide what to send.
    /// </summary>
    public sealed class SpellModeController
    {
        private readonly ICommandSink _sink;
        private readonly LocalPlayer _player;
        private readonly IWorldView _world;

        /// <summary>Cast mode for <paramref name="player"/>, sending to <paramref name="sink"/>, reading <paramref name="world"/>.</summary>
        public SpellModeController(ICommandSink sink, LocalPlayer player, IWorldView world)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        /// <summary>The spell chosen, or −1 (the original's 0xff).</summary>
        public int Spell { get; private set; } = -1;

        /// <summary>True while a spell is chosen.</summary>
        public bool IsActive => Spell >= 0;

        /// <summary>The last cast click's result (for the hint by the pointer).</summary>
        public SpellCastResult LastResult { get; private set; }

        /// <summary>
        /// Chooses <paramref name="spell"/> (a left click on its button); false when the match has no such enabled spell or the
        /// tribe neither has it nor holds a charge of it.
        /// </summary>
        public bool Select(int spell)
        {
            if ((uint)spell >= (uint)_world.Definitions.Source.Spells.Count || !_world.Definitions.Source.Spells[spell].Enabled)
            {
                return false;
            }

            TribeSpellState state = _world.Spells.State(_player.Tribe, spell);
            if (state.Availability == SpellAvailability.None && state.BonusCharges == 0 && !_world.Spells.IsInfinite(_player.Tribe))
            {
                return false;
            }

            Spell = spell;
            return true;
        }

        /// <summary>Leaves the mode (right click, Esc).</summary>
        public void Cancel() => Spell = -1;

        /// <summary>
        /// A left click on the map at <paramref name="ground"/> over <paramref name="target"/> (the thing under the pointer,
        /// else none): checks the payment like the original, then sends the cast (her own cell too). The point is the target's
        /// position when there is one. With <paramref name="keepMode"/> (Ctrl) the spell stays chosen; with
        /// <paramref name="approachOnly"/> (Alt) the shaman only walks into range (the original's option bit 0x20000 flips the
        /// cast-on-arrival bit 0x80; casting on arrival is the default).
        /// </summary>
        public SpellCastResult Cast(WorldCoord ground, EntityId target, bool keepMode, bool approachOnly = false)
        {
            if (!IsActive)
            {
                return LastResult = SpellCastResult.NotActive;
            }

            if (_world.SpellCharging.CanPay(_player.Tribe, Spell) != CastRefusal.None)
            {
                return LastResult = SpellCastResult.CannotPay;
            }

            // [P]: a spell may be cast on the cells round the shaman and on her own cell (the original refuses her cell, hint
            // 598). Pointing at her casts on the ground under her, not on her.
            WorldCoord point = AimPoint(target, ground);
            if (target == _world.ShamanLife.ShamanOf(_player.Tribe))
            {
                target = EntityId.None;
            }

            CastFlags flags = approachOnly ? CastFlags.ApproachOnly : CastFlags.None;
            bool sent = _sink.Submit(new CastSpellCommand(Spell, point, target, flags), _player.Origin);
            if (sent && !keepMode)
            {
                Cancel();
            }

            return LastResult = sent ? SpellCastResult.Sent : SpellCastResult.Refused;
        }

        /// <summary>
        /// A right click on <paramref name="spell"/>'s button: plain toggles its charging, Shift sets every available spell to
        /// that new value, Ctrl charges only this one (again: back) [P: which modifier is which.
        /// </summary>
        public bool ToggleCharging(int spell, ModifierKeys modifiers)
        {
            if ((uint)spell >= (uint)_world.Spells.SpellCount)
            {
                return false;
            }

            SpellChargingScope scope = ScopeFor(modifiers);
            if (scope == SpellChargingScope.One && _world.Spells.State(_player.Tribe, spell).Availability == SpellAvailability.None)
            {
                return false; // packet 0x56 only for an available spell
            }

            bool on = _world.Spells.State(_player.Tribe, spell).Paused;
            return _sink.Submit(new SetSpellChargingCommand(spell, scope, on), _player.Origin);
        }

        /// <summary>The scope of a right click with <paramref name="modifiers"/>: Ctrl only, Shift all, else one.</summary>
        public static SpellChargingScope ScopeFor(ModifierKeys modifiers) =>
            (modifiers & ModifierKeys.Ctrl) != 0 ? SpellChargingScope.Only
            : (modifiers & ModifierKeys.Shift) != 0 ? SpellChargingScope.All
            : SpellChargingScope.One;

        /// <summary>
        /// A point of the cell the chosen spell would land on if it were cast now over <paramref name="target"/> or
        /// <paramref name="ground"/> (the outlined cell): <see cref="AimPoint"/>, but for a building in range, which is hit where it
        /// stands and not at its door.
        /// </summary>
        public WorldCoord LandingPoint(EntityId target, WorldCoord ground)
        {
            WorldCoord point = AimPoint(target, ground);
            return IsActive && _world.Entities.Buildings.TryRead(target, out int building)
                && SpellRange.InRange(_world, _world.ShamanLife.ShamanOf(_player.Tribe), Spell, point)
                    ? _world.Entities.Buildings.Read(building).Transform.Position
                    : point;
        }

        /// <summary>
        /// The point a click aims at: a pointed building's spawn point, the position of any other thing (a person, a vehicle, a
        /// tree …), else <paramref name="ground"/>, the ground under the pointer.
        /// </summary>
        public WorldCoord AimPoint(EntityId target, WorldCoord ground)
        {
            if (_world.Entities.Units.TryRead(target, out int unit))
            {
                return _world.Entities.Units.Read(unit).Transform.Position;
            }

            if (_world.Entities.Buildings.TryRead(target, out int building))
            {
                return BuildingPoints.Spawn(_world.Definitions, _world.Map.Metrics, in _world.Entities.Buildings.Read(building));
            }

            if (_world.Entities.Vehicles.TryRead(target, out int vehicle))
            {
                return _world.Entities.Vehicles.Read(vehicle).Transform.Position;
            }

            if (_world.Entities.Scenery.TryRead(target, out int scenery))
            {
                return _world.Entities.Scenery.Read(scenery).Transform.Position;
            }

            return ground;
        }
    }
}
