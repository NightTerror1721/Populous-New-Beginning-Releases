using Populous.AI.Claims;
using Populous.AI.Knowledge;
using Populous.AI.Tasks;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Spells;
using Populous.Simulation.Units;

namespace Populous.AI.Operations
{
    /// <summary>
    /// The shaman's self-defence («no veo que la chamán use hechizos defensivos para defenderse a sí misma»): while she was hit
    /// by an enemy tribe in the last <see cref="SelfDefenceHitTicks"/> or an enemy within <see cref="SelfDefenceCells"/> goes
    /// for her, she casts the best charged spell at the enemies round her, even hurt and from any task that holds her (not from
    /// a trance nor from a script), a quarter of <c>castDelay</c> (at least <see cref="SelfDefenceDelayTicks"/>) after the
    /// tribe's last cast and with no charges kept in reserve. Her own Retreat (an emergency once hurt) comes back after the
    /// cast.
    /// </summary>
    public sealed partial class SpellsModule
    {
        /// <summary>Enemies this close that go for her (or that she fights) are the ones she casts at, in cells.</summary>
        public const int SelfDefenceCells = 4;

        /// <summary>Least ticks after the tribe's last cast before a self-defence cast (else a quarter of <c>castDelay</c>).</summary>
        public const int SelfDefenceDelayTicks = 24;

        /// <summary>A hit on her counts as an attack for this many ticks.</summary>
        public const int SelfDefenceHitTicks = 96;

        /// <summary>Weight, in percent, of the enemy's expected loss in a self-defence cast (it saves her too).</summary>
        public const int SelfDefencePercent = 300;

        private long _herHitTick = long.MinValue / 2;

        /// <summary>True when the shaman was taken for a self-defence cast this think.</summary>
        private bool SelfDefence(in AiContext context)
        {
            IWorldView view = context.View;
            EntityId shaman = view.ShamanLife.ShamanOf(context.Tribe);
            int delay = System.Math.Max(context.Clock.Ticks(SelfDefenceDelayTicks), context.Parameters.Get(_ai.SpellParameters.CastDelay) / 4);
            if (shaman.IsNone || !view.Entities.Units.TryRead(shaman, out int slot) || context.Tick - _lastCast < delay)
            {
                return false;
            }

            ref readonly UnitData her = ref view.Entities.Units.Read(slot);
            if (!LifeMachine.CanTakeOrders(in her) || her.InVehicle || her.InBuilding || CastTaskHandler.IsCasting(in her) || !UnderAttack(context, shaman, in her))
            {
                return false;
            }

            ClaimOwner owner = context.Claims.OwnerOf(shaman);
            AiTaskId holder = owner.Task;
            if (owner.IsScript || (!holder.IsNone && context.Tasks.IsLive(holder) && IsSelfDefence(context.Tasks.Get(holder))))
            {
                return false;
            }

            Gather(context, her.Transform.Position, _ai.Base, false);
            int spell = ChooseSelfDefence(context, shaman, her.Transform.Position, out WorldCoord point);
            if (spell < 0 || !context.Ai.TryCreateTask(AiTaskKind.CastSpell, AiPriorityClass.Emergency, AiTaskOriginKind.Module, Id.Value, out AiTaskId task))
            {
                return false;
            }

            ref AiTask cast = ref context.Tasks.Get(task);
            cast.TargetEntity = shaman;
            cast.TargetPoint = point;
            cast.DefinitionId = spell;
            cast.CastMode = CastTaskHandler.SelfDefence;
            if (!context.Ai.TakeUnit(shaman, task)) // whatever held her (her Retreat too) comes back once the cast is done
            {
                context.Ai.CancelTask(task);
                return false;
            }

            return true;
        }

        private static bool IsSelfDefence(in AiTask task) => task.Kind == AiTaskKind.CastSpell && task.CastMode == CastTaskHandler.SelfDefence;

        // She fights, was hit lately, or an enemy close by has her as its target.
        private bool UnderAttack(in AiContext context, EntityId shaman, in UnitData her)
        {
            if (context.Tick - _herHitTick <= context.Clock.Ticks(SelfDefenceHitTicks))
            {
                return true;
            }

            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            EntityPoolView<UnitData> units = view.Entities.Units;
            int reach = SelfDefenceCells * MapMetrics.UnitsPerCell;
            for (int slot = 0; slot < units.HighWater; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Activity.Target == shaman && unit.Activity.Kind != ActivityKinds.Cast && unit.Health > 0 && view.Relations.AreEnemies(context.Tribe, unit.Owner)
                    && metrics.IsWithinUnits(unit.Transform.Position, her.Transform.Position, reach))
                {
                    return true;
                }
            }

            return false;
        }

        // The charged spell (any but economy, no reserve kept) and enemy point near her with the most value per mana, or -1.
        private int ChooseSelfDefence(in AiContext context, EntityId shaman, WorldCoord at, out WorldCoord bestPoint)
        {
            IWorldView view = context.View;
            MapMetrics metrics = view.Map.Metrics;
            AiContentIndex content = _ai.Shared.Content;
            int friendlyFire = context.Parameters.Get(_ai.SpellParameters.FriendlyFire);
            int reach = SelfDefenceCells * MapMetrics.UnitsPerCell;
            int best = -1;
            long bestPerMana = 0;
            bestPoint = default;
            for (int spell = 0; spell < content.SpellCount; spell++)
            {
                AiTraits traits = content.Spell(spell);
                int cost = _ai.Valuation.ManaCost(spell);
                ref readonly TribeSpellState state = ref view.Spells.State(context.Tribe, spell);
                if (traits.Effect.IsNone || traits.SpellRole == AiSpellRole.Economy || (traits.Roles & AiRoles.Terrain) != 0 // never a terrain spell
                    || !content.IsSpellEnabled(spell) || cost <= 0 || state.Charges + state.BonusCharges <= 0)
                {
                    continue;
                }

                for (int i = 0; i < _markCount; i++)
                {
                    WorldCoord point = _marks[i].At;
                    if (!_marks[i].Enemy || _marks[i].Building || !IsAim(context, traits.Effect, in _marks[i]) || !metrics.IsWithinUnits(point, at, reach) || !SpellRange.InRange(view, shaman, spell, point)
                        || (traits.Danger.RadiusCells > 0 && metrics.IsWithinUnits(point, at, Reach(traits.Danger.RadiusCells))))
                    {
                        continue;
                    }

                    long value = Score(context, traits.Effect, traits.Danger, point, friendlyFire, SelfDefencePercent, out int targets);
                    if (targets <= 0 || value <= 0)
                    {
                        continue;
                    }

                    long perMana = value * 100 / cost;
                    if (perMana > bestPerMana)
                    {
                        bestPerMana = perMana;
                        best = spell;
                        bestPoint = point;
                    }
                }
            }

            return best;
        }

        // A hit on her by an enemy (EffectEvents.UnitDamaged: A = the unit, C = the source tribe).
        private void ObserveHit(in Simulation.Events.SimEvent simEvent, in AiContext context)
        {
            TribeId source = TribeId.FromRaw((int)simEvent.C);
            if (source == context.Tribe || source.IsNeutral || !EntityId.TryFromRaw(unchecked((ulong)simEvent.A), out EntityId unit)
                || unit != context.View.ShamanLife.ShamanOf(context.Tribe))
            {
                return;
            }

            _herHitTick = context.Tick;
        }
    }
}
