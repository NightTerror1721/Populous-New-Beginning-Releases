using System;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Serialization;
using Populous.Data.Definitions;
using Populous.Simulation.Events;
using Populous.Simulation.Tribes;

namespace Populous.Simulation.Spells
{
    /// <summary>
    /// The mana economy of spells: income to the tribe's charging spells (split evenly, the remainder dropped; a full spell
    /// gains a charge and its surplus is split again; what is left goes to the pool, wasted past its maximum); casting checks
    /// and spends a normal charge first, then a bonus one. Every tribe pays the same way, human or computer (the original's
    /// computer mana pool is gone).
    /// </summary>
    public sealed class SpellCharging : IManaIncome, ISpellChargingView
    {
        /// <summary><c>spell.charged</c>: A tribe, B spell, C charges.</summary>
        public static readonly SimEventKind Charged = new SimEventKind(620);

        /// <summary><c>mana.wasted</c>: A tribe, B amount.</summary>
        public static readonly SimEventKind Wasted = new SimEventKind(624);

        /// <summary>
        /// <c>mana.given</c>: A tribe, B amount: mana shared over the charging spells at once (the start mana,
        /// <c>give-mana</c>; none when no spell charges); the HUD shows the charge bars' new state without gliding.
        /// </summary>
        public static readonly SimEventKind Given = new SimEventKind(627);

        private const int Slots = TribeId.MaxTribes + 1;

        private readonly World _world;
        private readonly int[] _charging = new int[64];
        private readonly int[] _lastIncome = new int[TribeId.MaxTribes + 1];
        private readonly int[] _optimal = new int[TribeId.MaxTribes + 1];

        internal SpellCharging(World world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        private SpellBook Book => _world.Spells;

        /// <summary>
        /// What draws on each update before and after the spells (the training buildings, plan F11.6); null = nothing. Set
        /// once by the world.
        /// </summary>
        public IManaSink Sink { get; internal set; }

        /// <inheritdoc />
        public void Receive(TribeId tribe, int amount)
        {
            if (tribe.IsNeutral)
            {
                return;
            }

            _lastIncome[tribe.Raw] = amount;
            Share(tribe, amount, true);
        }

        /// <inheritdoc />
        public void Distribute(TribeId tribe, int amount, bool atOnce)
        {
            if (!tribe.IsNeutral && amount != 0)
            {
                bool bars = atOnce && Charging(tribe, false) > 0; // only when a charge bar takes some
                Share(tribe, amount, false);
                if (bars)
                {
                    _world.Events?.Emit(new SimEvent(_world.Tick, Given, tribe.Raw, amount, 0, 0));
                }
            }
        }

        private void Share(TribeId tribe, int amount, bool income)
        {
            int training = 0;
            if (Sink != null && amount >= 0)
            {
                // Refunds join the update, training takes its share first.
                amount = (int)Math.Min(int.MaxValue, (long)amount + Sink.Release(tribe));
                training = Sink.Share(tribe, amount);
                amount -= training;
            }

            if (income)
            {
                _optimal[tribe.Raw] = Optimal(tribe, training);
            }

            if (amount == 0)
            {
                return;
            }

            int left = amount;
            for (int round = 0; round < 8 && left != 0; round++)
            {
                int count = Charging(tribe, left < 0);
                if (count == 0)
                {
                    break;
                }

                // Every spell takes the same whole share, so spells of equal cost charge at the same pace; the remainder is
                // dropped unless a spell fills up (it is then split again with the surplus), and an amount no larger than the
                // number of spells gives nothing.
                int share = Math.Abs(left) > count ? left / count : 0;
                if (share == 0)
                {
                    left = 0;
                    break;
                }

                left -= share * count;
                bool filled = false;
                for (int i = 0; i < count; i++)
                {
                    int spell = _charging[i];
                    ref TribeSpellState state = ref Book.State(tribe, spell);
                    state.Progress += share;
                    if (state.Progress < 0)
                    {
                        state.Progress = 0;
                        continue;
                    }

                    SpellDefinition definition = _world.Definitions.Source.Spells[spell];
                    if (definition.ManaCost <= 0)
                    {
                        continue;
                    }

                    while (state.Progress >= definition.ManaCost && !state.IsFull(definition.MaxCharges))
                    {
                        state.Progress -= definition.ManaCost;
                        state.Charges++;
                        _world.Events?.Emit(new SimEvent(_world.Tick, Charged, tribe.Raw, spell, state.Charges, 0));
                    }

                    if (state.IsFull(definition.MaxCharges) && state.Progress > 0)
                    {
                        left += state.Progress; // full: the surplus is split again
                        state.Progress = 0;
                    }

                    filled |= state.IsFull(definition.MaxCharges);
                }

                if (!filled)
                {
                    left = 0;
                }
            }

            if (left > 0 && Sink != null)
            {
                left -= Sink.TakeLeft(tribe, left); // what no spell can take goes back to the training buildings
            }

            if (left > 0)
            {
                // What no spell or training takes goes to the pool; past the pool's maximum it is wasted.
                int before = _world.Tribes[tribe].Mana;
                _world.Tribes.AddMana(tribe, left);
                int wasted = left - (_world.Tribes[tribe].Mana - before);
                if (wasted > 0)
                {
                    _world.Events?.Emit(new SimEvent(_world.Tick, Wasted, tribe.Raw, wasted, 0, 0));
                }
            }
        }

        /// <summary>The tribe's income of the last mana update (the charge-rate bar's value); 0 before one.</summary>
        public int LastIncome(TribeId tribe) => _lastIncome[tribe.Raw];

        /// <summary>
        /// The income per update that charges the tribe's dearest charging spell in its <c>optimalChargeSeconds</c> with every
        /// charging spell taking its share, plus this update's training share (the bar's scale). 0 when nothing charges. Not
        /// part of the state hash: recomputed every update.
        /// </summary>
        public int OptimalIncome(TribeId tribe) => _optimal[tribe.Raw];

        private int Optimal(TribeId tribe, int training)
        {
            int count = Charging(tribe, false);
            int dearest = -1, cost = 0;
            for (int i = 0; i < count; i++)
            {
                SpellDefinition definition = _world.Definitions.Source.Spells[_charging[i]];
                if (definition.ManaCost > cost)
                {
                    cost = definition.ManaCost;
                    dearest = _charging[i];
                }
            }

            if (dearest < 0)
            {
                return 0;
            }

            // Updates in the optimal time: (ticks per second · seconds) / (ticks per turn · turns per update).
            long ticks = (long)_world.Rate.TicksPerSecond * _world.Definitions.Source.Spells[dearest].OptimalChargeSeconds;
            long perUpdate = (long)Math.Max(1, _world.ActivityTicksPerTurn) * Math.Max(1, _world.Definitions.Source.Economy.Mana.EveryTurns);
            long updates = ticks / perUpdate;
            long optimal = updates > 0 ? ((long)cost * count / updates) + training : training;
            return (int)Math.Min(int.MaxValue, optimal);
        }

        /// <summary>Whether the tribe may cast the spell now (a charge or a bonus charge; always while its infinite-spells cheat is on).</summary>
        public CastRefusal CanPay(TribeId tribe, int spell)
        {
            if ((uint)spell >= (uint)Book.SpellCount || !_world.Definitions.Source.Spells[spell].Enabled)
            {
                return CastRefusal.NoSpell;
            }

            if (Book.IsInfinite(tribe))
            {
                return CastRefusal.None;
            }

            ref TribeSpellState state = ref Book.State(tribe, spell);
            if (state.BonusCharges > 0)
            {
                return CastRefusal.None;
            }

            if (state.Availability == SpellAvailability.None)
            {
                return CastRefusal.NoCharge;
            }

            return state.Charges > 0 ? CastRefusal.None : CastRefusal.NoCharge;
        }

        /// <summary>Pays for one cast: a normal charge first, then a bonus charge; nothing under the infinite-spells cheat. False when it cannot.</summary>
        public bool Spend(TribeId tribe, int spell)
        {
            if (CanPay(tribe, spell) != CastRefusal.None)
            {
                return false;
            }

            ref TribeSpellState state = ref Book.State(tribe, spell);
            state.CastCount++;
            if (Book.IsInfinite(tribe))
            {
                return true; // the infinite-spells cheat: nothing is paid
            }

            if (state.Availability != SpellAvailability.None && state.Charges > 0)
            {
                state.Charges--;
                return true;
            }

            state.BonusCharges--;
            return true;
        }

        /// <summary>
        /// The mana a tribe holds and has not spent yet: the charges' progress and the training buildings'. A ready charge is
        /// spent mana.
        /// </summary>
        public long HeldMana(TribeId tribe)
        {
            long held = Sink?.Held(tribe) ?? 0;
            for (int s = 0; s < Book.SpellCount; s++)
            {
                held += Book.State(tribe, s).Progress;
            }

            return held;
        }

        /// <summary>
        /// Takes <paramref name="amount"/> of the tribe's held mana (the shaman's death): the training buildings give up to
        /// half of it, the spells the rest in equal parts, and what one lacks the others give. Returns how much was taken.
        /// </summary>
        public long TakeHeld(TribeId tribe, long amount)
        {
            long left = amount;
            if (Sink != null)
            {
                left -= Sink.Drain(tribe, (int)Math.Min(int.MaxValue, amount / 2));
            }

            while (left > 0)
            {
                int count = 0;
                for (int s = 0; s < Book.SpellCount; s++)
                {
                    count += IntMath.Bit(Book.State(tribe, s).Progress > 0);
                }

                if (count == 0)
                {
                    break;
                }

                long share = Math.Max(1, left / count);
                for (int s = 0; s < Book.SpellCount && left > 0; s++)
                {
                    ref TribeSpellState state = ref Book.State(tribe, s);
                    int taken = (int)Math.Min(left, Math.Min(share, Math.Max(0, state.Progress)));
                    state.Progress -= taken;
                    left -= taken;
                }
            }

            return amount - left;
        }

        // The spells charging (available, enabled, below their maximum in shots, bonus ones included, not paused); draining
        // takes any with progress (a spell filled by a gift keeps its frozen progress, as the original).
        private int Charging(TribeId tribe, bool draining)
        {
            int count = 0;
            for (int s = 0; s < Book.SpellCount && count < _charging.Length; s++)
            {
                ref TribeSpellState state = ref Book.State(tribe, s);
                SpellDefinition definition = _world.Definitions.Source.Spells[s];
                if (state.Availability == SpellAvailability.None || !definition.Enabled || state.Paused)
                {
                    continue;
                }

                if (draining ? state.Progress > 0 : !state.IsFull(definition.MaxCharges))
                {
                    _charging[count++] = s;
                }
            }

            return count;
        }

        /// <summary>Writes the state (plan F17.3; every field that changes during a match, by hand).</summary>
        internal void WriteState(StateWriter writer)
        {
            writer.AddArray(_charging);
            writer.AddArray(_lastIncome);
            writer.AddArray(_optimal);
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote.</summary>
        internal void ReadState(StateReader reader)
        {
            reader.ReadArray(_charging.AsSpan());
            reader.ReadArray(_lastIncome.AsSpan());
            reader.ReadArray(_optimal.AsSpan());
        }
    }
}
