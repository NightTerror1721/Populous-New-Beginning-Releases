using System;
using Populous.Core.Identity;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Pieces;
using Populous.Simulation.Spells;

namespace Populous.Simulation.Triggers
{
    /// <summary>
    /// The rewards a tribe gets for worship (plan F10.7, D24–D26): spell charges, a spell for good, building uses, a building for
    /// good, mana. Each is a reward piece with its look; the site previews the ones that preview by default (permanent ones).
    /// </summary>
    public static class RewardPieces
    {
        /// <summary>Id of the preview effect.</summary>
        public const string PreviewEffect = "reward-preview";

        /// <summary>
        /// How high the <c>reward-icon</c> cue draws the icon over the ground (its visual's <c>height</c> in effects.json; in
        /// the original: 800). Over the vault the original puts it at the vault's attach point 1 instead (D8,
        /// <see cref="PreviewPoint"/>).
        /// </summary>
        public const int IconLift = 800;

        /// <summary>Attach point of the vault the icon sits on.</summary>
        public const int VaultIconPoint = 1;

        internal static void Register(PieceRegistry registry)
        {
            registry.Add(new SpellChargesReward());
            registry.Add(new SpellPermanentReward());
            registry.Add(new BuildingUsesReward());
            registry.Add(new BuildingPermanentReward());
            registry.Add(new ManaReward());
        }

        /// <summary>
        /// Mana to a tribe, now or after <paramref name="delayTurns"/> (the original's queued transfer).
        /// <paramref name="slow"/> (a discovery's <c>mana</c> reward): it trickles into the spells; otherwise
        /// (<c>give-mana</c>) it is shared out at once (only discoveries and shaman kills trickle).
        /// </summary>
        public static void GiveMana(World world, TribeId tribe, int amount, int delayTurns, bool slow)
        {
            if (tribe.IsNeutral)
            {
                return;
            }

            // a trigger's own delay schedules it apart (a landing cannot release it early).
            if (delayTurns > 0)
            {
                world.Tribes.ScheduleMana(tribe, amount, (world.Tick / world.ActivityTicksPerTurn) + delayTurns, slow);
            }
            else if (slow)
            {
                world.Tribes.QueueMana(tribe, amount, 0);
            }
            else
            {
                world.Tribes.GiveMana(tribe, amount);
            }
        }

        /// <summary>
        /// The site previews of the level (D26): for each trigger whose give-rewards previews (auto: a vault of knowledge's
        /// site with any reward that previews by default; always; never), the effect <see cref="PreviewEffect"/> over its site
        /// until the trigger fires. Ours: only a vault's permanent rewards stay in sight, any other shows only when it is
        /// found, as the temporary ones.
        /// </summary>
        public static void StartPreviews(World world)
        {
            PieceContent content = world.Definitions.Content;
            if (!content.TryFindEffect(PreviewEffect, out int preview) || !content.Registry.TryGet("give-rewards", out int give))
            {
                return;
            }

            Span<int> values = stackalloc int[1]; // once, out of the loops (a stackalloc per pass grows the stack until return)
            for (int i = 0; i < world.Triggers.Count; i++)
            {
                CompiledTrigger trigger = world.Triggers[i];
                if (trigger.Actions < 0 || trigger.Site.IsNone)
                {
                    continue;
                }

                foreach (CompiledPiece action in content.Tables.ActionLists.Uses(trigger.Actions))
                {
                    if (action.Piece != give)
                    {
                        continue;
                    }

                    int list = content.Tables.Pool[action.Args];
                    int mode = content.Tables.Pool[action.Args + 1];
                    if (mode == 2 || (mode == 0 && (!Worship.WorshipSites.IsVault(world, trigger.Site) || !AnyPreviews(content, list))))
                    {
                        continue;
                    }

                    values[0] = list;
                    var spawn = new EffectSpawn
                    {
                        Owner = trigger.Source.Owner,
                        Target = trigger.Position,
                        TargetEntity = trigger.Site,
                        Source = trigger.Site,
                    };
                    PreviewPoint(world, trigger.Site, ref spawn);
                    world.Triggers.State(i).Preview = world.EffectServices.Spawner.Spawn(preview, in spawn, new EffectArgs(values, 1));
                }
            }
        }

        /// <summary>
        /// Where a site's icon stands, waiting and found: over the vault, on its attach point <see cref="VaultIconPoint"/> at
        /// that point's height (the spawn's height lifts the effect by what the point has over the cue's own
        /// <see cref="IconLift"/>); elsewhere 800 over the ground where the spawn stands (the original: the discovery's own
        /// place, which the import does not keep; the trigger's place instead).
        /// </summary>
        public static void PreviewPoint(World world, EntityId site, ref EffectSpawn spawn)
        {
            if (!Worship.WorshipSites.IsVault(world, site))
            {
                return;
            }

            if (Buildings.BuildingPoints.TryAttach(world.Definitions, world.Map.Metrics, in world.Entities.Buildings.Get(site), VaultIconPoint,
                    out Populous.Core.Spatial.WorldCoord at, out int height))
            {
                spawn.Target = at;
                spawn.Height = Math.Max(0, height - IconLift);
                spawn.Stays = true; // placed once, on its first turn
            }
        }

        /// <summary>
        /// The look of the first reward of action list <paramref name="list"/> (for the icon), or false. A reward wrapped in a
        /// <c>give-rewards</c> action (a trigger's usual action list) counts: its reward list is searched too.
        /// </summary>
        public static bool TryLook(PieceContent content, int list, out RewardLook look)
        {
            int give = content.Registry.TryGet("give-rewards", out int g) ? g : -1;
            foreach (CompiledPiece use in content.Tables.ActionLists.Uses(list))
            {
                if (content.Registry[use.Piece] is IRewardPiece reward)
                {
                    look = reward.Look(content.Tables.Pool.Slice(use.Args, use.ArgCount));
                    return true;
                }

                if (use.Piece == give && TryLook(content, content.Tables.Pool[use.Args], out look))
                {
                    return true;
                }
            }

            look = default;
            return false;
        }

        private static bool AnyPreviews(PieceContent content, int list)
        {
            foreach (CompiledPiece use in content.Tables.ActionLists.Uses(list))
            {
                if (content.Registry[use.Piece] is IRewardPiece reward && reward.Look(content.Tables.Pool.Slice(use.Args, use.ArgCount)).Preview)
                {
                    return true;
                }
            }

            return false;
        }

        internal static void Given(ref PieceContext c, int piece, int definition, int count) =>
            c.Services.World.Events?.Emit(new SimEvent(c.Services.World.Tick, TriggerEvents.RewardGiven, c.Tribe.Raw, piece, definition, count));
    }

    /// <summary><c>spell-charges</c>: bonus charges of a spell that never recharge (castable even if the spell is not available).</summary>
    internal sealed class SpellChargesReward : IRewardPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema(SpellDiscoveries.ChargesPiece, PieceFamily.Reward, "Bonus charges of a spell (normal + bonus never pass its max charges; the rest is lost).", 0,
            PieceParam.Definition("spell", "spells"), PieceParam.Int("charges", 1, 1, SpellBook.MaxBonusCharges));

        public RewardLook Look(ReadOnlySpan<int> args) => new RewardLook(RewardLookKind.Spell, args[0], args[1], false);

        public StepOutcome Run(ref PieceContext c)
        {
            c.Services.World.Spells.AddBonusCharges(c.Tribe, c.Arg(0), c.Arg(1));
            RewardPieces.Given(ref c, 0, c.Arg(0), c.Arg(1));
            return StepOutcome.Hit;
        }
    }

    /// <summary><c>spell-permanent</c>: the spell becomes available (with one free charge) for the level or the campaign.</summary>
    internal sealed class SpellPermanentReward : IRewardPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema(SpellDiscoveries.PermanentPiece, PieceFamily.Reward, "A spell for good.", 0,
            PieceParam.Definition("spell", "spells"), PieceParam.Choice("scope", "level", "campaign"));

        public RewardLook Look(ReadOnlySpan<int> args) => new RewardLook(RewardLookKind.Spell, args[0], 0, true);

        public StepOutcome Run(ref PieceContext c)
        {
            c.Services.World.Spells.Grant(c.Tribe, c.Arg(0), c.Arg(1) == 1 ? SpellAvailability.Campaign : SpellAvailability.ThisLevel);
            RewardPieces.Given(ref c, 1, c.Arg(0), 0);
            return StepOutcome.Hit;
        }
    }

    /// <summary><c>building-uses</c>: the tribe may place a building it does not have n times.</summary>
    internal sealed class BuildingUsesReward : IRewardPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("building-uses", PieceFamily.Reward, "Plans of a building the tribe may place.", 0,
            PieceParam.Definition("building", "buildings"), PieceParam.Int("uses", 1, 1, 1000));

        public RewardLook Look(ReadOnlySpan<int> args) => new RewardLook(RewardLookKind.Building, args[0], args[1], false);

        public StepOutcome Run(ref PieceContext c)
        {
            c.Services.World.Tribes.AddUses(c.Tribe, DefinitionIndex.FromInt(c.Arg(0)), c.Arg(1));
            RewardPieces.Given(ref c, 2, c.Arg(0), c.Arg(1));
            return StepOutcome.Hit;
        }
    }

    /// <summary><c>building-permanent</c>: the building becomes available for the level or the campaign.</summary>
    internal sealed class BuildingPermanentReward : IRewardPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("building-permanent", PieceFamily.Reward, "A building for good.", 0,
            PieceParam.Definition("building", "buildings"), PieceParam.Choice("scope", "level", "campaign"));

        public RewardLook Look(ReadOnlySpan<int> args) => new RewardLook(RewardLookKind.Building, args[0], 0, true);

        public StepOutcome Run(ref PieceContext c)
        {
            c.Services.World.Tribes.SetAvailable(c.Tribe, DefinitionIndex.FromInt(c.Arg(0)), true);
            RewardPieces.Given(ref c, 3, c.Arg(0), 0);
            return StepOutcome.Hit;
        }
    }

    /// <summary><c>mana</c>: mana to the tribe after a delay (the original's 1,000 turns).</summary>
    internal sealed class ManaReward : IRewardPiece
    {
        public PieceSchema Schema { get; } = new PieceSchema("mana", PieceFamily.Reward, "Mana for the tribe.", 0,
            PieceParam.Int("amount", 0, 0, int.MaxValue, true), PieceParam.Int("delayTurns", 1000, 0, int.MaxValue));

        public RewardLook Look(ReadOnlySpan<int> args) => new RewardLook(RewardLookKind.Mana, -1, args[0], false);

        public StepOutcome Run(ref PieceContext c)
        {
            RewardPieces.GiveMana(c.Services.World, c.Tribe, c.Arg(0), c.Arg(1), true);
            RewardPieces.Given(ref c, 4, -1, c.Arg(0));
            return StepOutcome.Hit;
        }
    }
}
