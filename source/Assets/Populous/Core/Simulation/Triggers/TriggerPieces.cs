using System;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Data.Levels;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Pieces;
using Populous.Simulation.Spatial;
using Populous.Simulation.Statuses;
using Populous.Simulation.Worship;

namespace Populous.Simulation.Triggers
{
    /// <summary>The pieces of triggers (plan F10.6): conditions presence, worship, tribe-defeated; actions spawn-linked, activate-trigger, fill-charges, give-mana, give-rewards, win-match.</summary>
    internal static class TriggerPieces
    {
        public static void Register(PieceRegistry registry)
        {
            registry.Add(new PresenceCondition());
            registry.Add(new WorshipCondition());
            registry.Add(new TribeDefeatedCondition());
            registry.Add(new SpawnLinkedPiece());
            registry.Add(new ActivateTriggerPiece());
            registry.Add(new FillChargesPiece());
            registry.Add(new GiveManaPiece());
            registry.Add(new GiveRewardsPiece());
            registry.Add(new WinMatchPiece());
        }

        /// <summary>True on the turns the original checks presence and worship (every 4th).</summary>
        public static bool IsCheckTurn(long turn) => (turn & 3) == 0;
    }

    /// <summary>
    /// <c>presence</c>: someone of a tribe stands in the trigger's (2r + 1)² cells: any person but ghosts, a shaman, or units of
    /// one definition. Met by the tribe with the most there (ties: the lowest id). Checked every 4th turn.
    /// </summary>
    internal sealed class PresenceCondition : IConditionPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("presence", PieceFamily.Condition, "Someone of a tribe is in the area.", 0,
            PieceParam.Choice("who", "person", "shaman", "unit"), PieceParam.Definition("unit", "units", false), PieceParam.Int("count", 1, 1, 1000));

        public void Evaluate(ref ConditionContext c)
        {
            if (!TriggerPieces.IsCheckTurn(c.Turn))
            {
                return;
            }

            World world = c.Services.World;
            EntityRegistry entities = world.Entities;
            MapMetrics metrics = entities.Metrics;
            CellCoord centre = metrics.CellOf(c.Position);
            Span<int> counts = stackalloc int[TribeId.MaxTribes + 1];
            for (int dz = -c.CellRadius; dz <= c.CellRadius; dz++)
            {
                for (int dx = -c.CellRadius; dx <= c.CellRadius; dx++)
                {
                    int cell = metrics.CellIndex(new CellCoord(centre.X + dx, centre.Z + dz));
                    for (int slot = entities.UnitIndex.First(cell); slot != SpatialIndex.None; slot = entities.UnitIndex.Next(slot))
                    {
                        ref UnitData unit = ref entities.Units.AtSlot(slot);
                        if (unit.Owner.IsNeutral || unit.Life == Populous.Simulation.Units.UnitLife.Dying || unit.Statuses.Has(StatusModifierKind.Ghost))
                        {
                            continue;
                        }

                        int who = c.Arg(0);
                        if ((who == 1 && entities.Definitions.Unit(unit.Definition).Role != UnitRole.Shaman) || (who == 2 && unit.Definition.Value != c.Arg(1)))
                        {
                            continue;
                        }

                        counts[unit.Owner.Raw]++;
                    }
                }
            }

            int best = 0;
            for (int t = 1; t <= TribeId.MaxTribes; t++)
            {
                if (counts[t] >= c.Arg(2) && counts[t] > counts[best])
                {
                    best = t;
                }
            }

            c.Met = best != 0;
            c.MetTribe = TribeId.FromRaw(best);
        }
    }

    /// <summary>
    /// <c>worship</c>: a tribe worships at the trigger's site (counted by the <see cref="WorshipSiteSystem"/>). Every 4th turn each
    /// tribe's progress grows by P² / (P − min(n, P) + 1)² for n praying people (P = people for the full rate) and falls by P²
    /// when nobody of the tribe prays; met at (needed + growth) · P² by the first tribe there (ties: the lowest id).
    /// </summary>
    internal sealed class WorshipCondition : IConditionPiece
    {
        /// <summary>Argument: who counts (<see cref="WorshipSites.Who"/>).</summary>
        internal const int WhoArg = 0;

        /// <summary>Argument: the people for the full rate (P).</summary>
        internal const int PeopleArg = 2;

        /// <summary>Argument: the worship needed (W, × P²).</summary>
        internal const int NeededArg = 3;

        public PieceSchema Schema { get; } = new PieceSchema("worship", PieceFamily.Condition, "A tribe worships at a site long enough.", 0,
            PieceParam.Choice("who", "person", "shaman"), PieceParam.Bool("inside"), PieceParam.Int("peopleForFullRate", 1, 1, 100),
            PieceParam.Int("needed", 1, 1, 100000), PieceParam.Int("site", -1, -1, int.MaxValue));

        public void Evaluate(ref ConditionContext c)
        {
            if (!TriggerPieces.IsCheckTurn(c.Turn) || c.Subject.IsNone || c.TriggerPlusOne == 0)
            {
                return;
            }

            SiteBindings sites = c.Services.World.SiteBindings;
            long p = c.Arg(PeopleArg);
            long full = p * p;
            long needed = (c.Arg(NeededArg) + (long)c.Extra) * full;
            bool shamans = (WorshipSites.Who)c.Arg(WhoArg) == WorshipSites.Who.Shaman;
            int met = 0;
            for (int t = 1; t <= TribeId.MaxTribes; t++)
            {
                int n = sites.Counted(c.TriggerPlusOne - 1, TribeId.FromRaw(t), shamans);
                long progress = c.Progress[t];
                if (n > 0)
                {
                    long d = p - Math.Min(n, p) + 1;
                    progress += full / (d * d);
                }
                else
                {
                    progress = Math.Max(0, progress - full);
                }

                progress = Math.Min(progress, needed);
                c.Progress[t] = (int)Math.Min(int.MaxValue, progress);
                if (met == 0 && progress >= needed)
                {
                    met = t;
                }
            }

            c.Met = met != 0;
            c.MetTribe = TribeId.FromRaw(met);
        }
    }

    /// <summary><c>tribe-defeated</c>: the tribe has nobody left (the original's player-dead trigger).</summary>
    internal sealed class TribeDefeatedCondition : IConditionPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("tribe-defeated", PieceFamily.Condition, "A tribe has nobody left.", 0,
            PieceParam.Int("tribe", 1, 1, TribeId.MaxTribes, true));

        public void Evaluate(ref ConditionContext c)
        {
            ref var state = ref c.Services.World.Tribes[TribeId.FromRaw(c.Arg(0))];
            c.Met = state.InPlay && state.People == 0;
            c.MetTribe = c.Owner;
        }
    }

    /// <summary>
    /// <c>spawn-linked</c>: spawns the effect and scenery templates the trigger links, owned by the template's owner or the firing
    /// tribe; a worship site comes up out of the ground (plan F12.5, D7).
    /// </summary>
    internal sealed class SpawnLinkedPiece : IActionPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("spawn-linked", PieceFamily.Action, "Spawns the trigger's linked templates.", 0);

        public StepOutcome Run(ref PieceContext c)
        {
            if (c.TriggerPlusOne == 0)
            {
                return StepOutcome.Continue;
            }

            World world = c.Services.World;
            LevelTrigger trigger = world.Triggers[c.TriggerPlusOne - 1].Source;
            bool any = false;
            foreach (LevelElementRef link in trigger.Links)
            {
                if (link.Kind != LevelElementKind.Placement)
                {
                    continue;
                }

                foreach (LevelEffectTemplate template in world.EffectTemplates)
                {
                    if (template.Placement != link.Index)
                    {
                        continue;
                    }

                    TribeId owner = trigger.LinkOwner == LinkOwner.FiringTribe ? c.Tribe : template.Owner;
                    var spawn = new EffectSpawn { Owner = owner, Target = template.Target, Origin = template.Position, Beneficiary = c.Tribe };
                    any |= !c.Services.Spawner.Spawn(template.Effect, in spawn).IsNone;
                }

                foreach (LevelSceneryTemplate template in world.SceneryTemplates)
                {
                    if (template.Placement == link.Index)
                    {
                        TribeId owner = trigger.LinkOwner == LinkOwner.FiringTribe ? c.Tribe : template.Owner;
                        any |= !SiteMotion.SpawnRising(world, in template, owner).IsNone;
                    }
                }
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }

    /// <summary><c>activate-trigger</c>: the triggers this trigger links fire at their next check.</summary>
    internal sealed class ActivateTriggerPiece : IActionPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("activate-trigger", PieceFamily.Action, "Activates the linked triggers.", 0);

        public StepOutcome Run(ref PieceContext c)
        {
            if (c.TriggerPlusOne == 0)
            {
                return StepOutcome.Continue;
            }

            World world = c.Services.World;
            bool any = false;
            foreach (LevelElementRef link in world.Triggers[c.TriggerPlusOne - 1].Source.Links)
            {
                if (link.Kind == LevelElementKind.Trigger)
                {
                    world.Triggers.Activate(link.Index);
                    any = true;
                }
            }

            return any ? StepOutcome.Hit : StepOutcome.Continue;
        }
    }

    /// <summary><c>fill-charges</c>: every available spell of the tribe gets its full charges (the original's fill-one-shots, effect 92).</summary>
    internal sealed class FillChargesPiece : IActionPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("fill-charges", PieceFamily.Action, "Fills the tribe's spell charges.", 0,
            PieceParam.Choice("tribe", "acting", "owner"));

        public StepOutcome Run(ref PieceContext c)
        {
            c.Services.World.Spells.FillAll(c.Arg(0) == 1 ? c.Owner : c.Tribe);
            return StepOutcome.Hit;
        }
    }

    /// <summary><c>give-mana</c>: mana to the tribe, at once or after a delay.</summary>
    internal sealed class GiveManaPiece : IActionPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("give-mana", PieceFamily.Action, "Gives mana to the tribe, whole and at once (a discovery's mana reward trickles instead).", 0,
            PieceParam.Int("amount", 0, int.MinValue, int.MaxValue, true), PieceParam.Int("delayTurns", 0, 0, int.MaxValue));

        public StepOutcome Run(ref PieceContext c)
        {
            RewardPieces.GiveMana(c.Services.World, c.Tribe, c.Arg(0), c.Arg(1), false);
            return StepOutcome.Hit;
        }
    }

    /// <summary>
    /// <c>give-rewards</c>: the rewards go to the firing tribe through the effect <c>reward-reveal</c> over the trigger's site
    /// (icon, then the grant), ending the site's preview; without that effect they are given at once.
    /// </summary>
    internal sealed class GiveRewardsPiece : IActionPiece
    {
        /// <summary>Id of the reveal effect.</summary>
        public const string RevealEffect = "reward-reveal";

        public PieceSchema Schema { get; } = new PieceSchema("give-rewards", PieceFamily.Action, "Gives rewards over the trigger's site.", 0,
            PieceParam.Actions("rewards"), PieceParam.Choice("preview", "auto", "always", "never"));

        public StepOutcome Run(ref PieceContext c)
        {
            EffectServices services = c.Services;
            World world = services.World;
            if (c.TriggerPlusOne > 0)
            {
                ref TriggerState state = ref world.Triggers.State(c.TriggerPlusOne - 1);
                if (!state.Preview.IsNone)
                {
                    services.End(state.Preview);
                    state.Preview = EntityId.None;
                }
            }

            if (!services.Content.TryFindEffect(RevealEffect, out int reveal))
            {
                PieceContext give = c;
                give.Tribe = c.Tribe;
                return services.RunActions(c.Arg(0), ref give) > 0 ? StepOutcome.Hit : StepOutcome.Continue;
            }

            Span<int> values = stackalloc int[1];
            values[0] = c.Arg(0);
            var spawn = new EffectSpawn
            {
                Owner = c.Tribe,
                Target = c.Position,
                Origin = c.Position,
                TargetEntity = c.TargetEntity,
                Source = c.Source,
                Beneficiary = c.Tribe,
            };
            RewardPieces.PreviewPoint(services.World, c.TargetEntity, ref spawn);
            return services.Spawner.Spawn(reveal, in spawn, new EffectArgs(values, 1)).IsNone ? StepOutcome.Continue : StepOutcome.Hit;
        }
    }
}
