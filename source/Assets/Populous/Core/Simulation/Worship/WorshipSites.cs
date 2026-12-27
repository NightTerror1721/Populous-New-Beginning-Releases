using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Mathematics;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Behaviours.Activities;
using Populous.Simulation.Entities;
using Populous.Simulation.Spatial;

namespace Populous.Simulation.Worship
{
    /// <summary>
    /// Worship sites (plan F10.7, D23; F12.5): scenery and buildings (the vault of knowledge) with the worship-site role. Finds the site of a
    /// cell, its worship block and who worships there.
    /// </summary>
    public static class WorshipSites
    {
        /// <summary>Who a worship condition counts.</summary>
        public enum Who : byte
        {
            /// <summary>Any person but ghosts.</summary>
            Person = 0,

            /// <summary>Only shamans.</summary>
            Shaman = 1,
        }

        /// <summary>The worship site standing on <paramref name="cell"/> (scenery first, then a vault), or none.</summary>
        public static EntityId SiteAt(World world, CellCoord cell)
        {
            EntityRegistry entities = world.Entities;
            int index = entities.Metrics.CellIndex(cell);
            for (int slot = entities.SceneryIndex.First(index); slot != SpatialIndex.None; slot = entities.SceneryIndex.Next(slot))
            {
                if ((world.Definitions.Scenery(entities.Scenery.AtSlot(slot).Definition).Roles & SceneryRoles.WorshipSite) != 0)
                {
                    return entities.Scenery.IdAt(slot);
                }
            }

            if (world.Footprints.TryGetBuilding(cell, out int building)
                && world.Definitions.Building(entities.Buildings.AtSlot(building).Definition).Definition.Has(BuildingRoles.WorshipSite))
            {
                return entities.Buildings.IdAt(building);
            }

            return EntityId.None;
        }

        /// <summary>
        /// How people worship at <paramref name="site"/> (plan F12.5): its scenery definition's block, the vault's block for the
        /// vault, or null when it is not a worship site.
        /// </summary>
        public static WorshipSiteDefinition DefinitionOf(IWorldView world, EntityId site)
        {
            if (site.Kind == EntityKind.Scenery && world.Entities.Scenery.TryRead(site, out int slot))
            {
                return world.Definitions.Scenery(world.Entities.Scenery.Read(slot).Definition).Worship;
            }

            return IsVault(world, site) ? WorshipSiteDefinition.Vault : null;
        }

        /// <summary>
        /// What a site whose trigger is in <paramref name="state"/> shows, <paramref name="leader"/> leading its worship (none:
        /// neutral): idle while the trigger is inactive, resting or spent, lit while it waits for its fire delay, worshipped
        /// while someone counts, else active (enough prayers 8). Lowering and rising are the motion's
        /// (<see cref="SiteMotion"/>); a lowering site's trigger is spent, so it shows idle.
        /// </summary>
        public static SiteState LookOf(in Triggers.TriggerState state, TribeId leader) =>
            state.Spent || IsResting(in state) ? SiteState.Idle
            : state.Delay >= 0 ? SiteState.Lit
            : !leader.IsNeutral ? SiteState.Worshipped
            : SiteState.Active;

        /// <summary>
        /// True while a trigger is not watching: inactive (dormant, not yet activated) or resting after a fire.
        /// </summary>
        public static bool IsResting(in Triggers.TriggerState state) => !state.Active || state.Cooldown > 0;

        /// <summary>
        /// True while <paramref name="site"/> is contested: people of 2 or more tribes were counted at it within its last
        /// <c>contestChecks</c> checks and its count is still above <c>contestOpenAbove</c>. Its worshippers then look for
        /// enemies while they pray (<see cref="Combat.AutoGuard"/>).
        /// </summary>
        public static bool IsContested(IWorldView world, EntityId site)
        {
            int trigger = world.SiteBindings.TriggerOf(site);
            WorshipSiteDefinition definition = trigger >= 0 ? DefinitionOf(world, site) : null;
            return definition != null && world.SiteBindings.Runtime(trigger).Contest > definition.ContestOpenAbove;
        }

        /// <summary>
        /// True when trigger <paramref name="trigger"/> wins the match (an action <c>win-match</c>: the victory gargoyle, plan F19.6
        /// §9.4); the AI and the HUD read it as a human sees the gargoyle's bar.
        /// </summary>
        public static bool WinsMatch(IWorldView world, int trigger)
        {
            if (trigger < 0 || trigger >= world.Triggers.Count)
            {
                return false;
            }

            IReadOnlyList<Data.Pieces.PieceUse> actions = world.Triggers[trigger].Source.Actions;
            for (int i = 0; actions != null && i < actions.Count; i++)
            {
                if (string.Equals(actions[i].Piece, Triggers.WinMatchPiece.Id, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The first trigger that wins the match (<see cref="WinsMatch"/>), or -1: the level has no victory gargoyle.</summary>
        public static int FindWinMatch(IWorldView world)
        {
            int count = world?.Triggers != null ? world.Triggers.Count : 0;
            for (int t = 0; t < count; t++)
            {
                if (WinsMatch(world, t))
                {
                    return t;
                }
            }

            return -1;
        }

        /// <summary>
        /// The tribe furthest with the worship at trigger <paramref name="trigger"/>'s site and its <paramref name="percent"/>
        /// (<see cref="PercentOf"/>); the lowest id on a tie, Neutral and 0 while nobody has a whole percent.
        /// </summary>
        public static TribeId Leader(IWorldView world, int trigger, out int percent)
        {
            percent = 0;
            TribeId leader = TribeId.Neutral;
            for (int raw = 1; raw <= TribeId.MaxTribes; raw++)
            {
                TribeId tribe = TribeId.FromRaw(raw);
                int p = PercentOf(world, trigger, tribe);
                if (p > percent)
                {
                    percent = p;
                    leader = tribe;
                }
            }

            return leader;
        }

        /// <summary>True when <paramref name="site"/> is a building site (the vault): its worshipper fires its
        /// trigger.</summary>
        public static bool IsVault(IWorldView world, EntityId site) =>
            site.Kind == EntityKind.Building && world.Entities.Buildings.TryRead(site, out int slot)
            && world.Definitions.Building(world.Entities.Buildings.Read(slot).Definition).Definition.Has(BuildingRoles.WorshipSite);

        /// <summary>
        /// People of <paramref name="tribe"/> counted at <paramref name="site"/> this turn (praying or resting at a pray position, or
        /// a shaman inside the vault; only shamans for <see cref="Who.Shaman"/>); 0 when no trigger is bound to the site.
        /// </summary>
        public static int Worshippers(IWorldView world, EntityId site, TribeId tribe, Who who)
        {
            ISiteBindingsView sites = world.SiteBindings;
            return sites.Counted(sites.TriggerOf(site), tribe, who == Who.Shaman);
        }

        /// <summary>
        /// The popup numbers of <paramref name="site"/> seen by <paramref name="viewer"/>: slots = the worship rule's people
        /// for the full rate, filled = the viewer's people counted there, bar = the most progress any tribe has toward the
        /// needed worship, or the rest done while the trigger rests. False, so no popup, when no trigger is bound to the site,
        /// it is spent, it has no worship rule or the site is going down.
        /// </summary>
        public static bool TryReadout(IWorldView world, EntityId site, TribeId viewer, out SiteReadout readout)
        {
            readout = default;
            ISiteBindingsView sites = world.SiteBindings;
            int trigger = sites.TriggerOf(site);
            if (trigger < 0 || trigger >= world.Triggers.Count)
            {
                return false;
            }

            ref readonly Triggers.TriggerState state = ref world.Triggers.State(trigger);
            if (state.Spent || sites.Runtime(trigger).State == SiteState.Lowering
                || !TryWorshipRule(world, trigger, out int condition, out long p, out long needed, out bool shamans))
            {
                return false;
            }

            Triggers.CompiledTrigger compiled = world.Triggers[trigger];
            readout.Trigger = trigger;
            readout.Slots = (int)p;
            readout.ShamansOnly = shamans;
            readout.BarMax = needed;
            ReadOnlySpan<int> progress = world.Triggers.ConditionBlock(trigger, condition).Slice(0, Effects.CompiledEffect.ProgressWords);
            for (int t = 1; t <= TribeId.MaxTribes && t < progress.Length; t++)
            {
                readout.Bar = Math.Max(readout.Bar, progress[t]);
            }

            readout.Filled = sites.Counted(trigger, viewer, readout.ShamansOnly);
            if (IsResting(in state))
            {
                int rest = Math.Max(1, compiled.Source.Gates.CooldownTurns);
                readout.Resting = true;
                readout.BarMax = rest;
                readout.Bar = state.Cooldown <= 0 ? 0 : Math.Max(0, rest - state.Cooldown);
            }

            readout.Bar = Math.Min(readout.Bar, readout.BarMax);
            return true;
        }

        /// <summary>
        /// How far <paramref name="tribe"/> is with the worship at trigger <paramref name="trigger"/>'s site, 0 … 100 (its progress
        /// over the needed worship); 0 when the trigger has no worship rule.
        /// </summary>
        public static int PercentOf(IWorldView world, int trigger, TribeId tribe)
        {
            if (tribe.IsNeutral || !TryWorshipRule(world, trigger, out int condition, out _, out long needed, out _) || needed <= 0)
            {
                return 0;
            }

            ReadOnlySpan<int> progress = world.Triggers.ConditionBlock(trigger, condition).Slice(0, Effects.CompiledEffect.ProgressWords);
            long done = tribe.Raw < progress.Length ? progress[tribe.Raw] : 0;
            return (int)Math.Max(0, Math.Min(100, done * 100 / needed));
        }

        // The first worship condition of trigger t: its index, P, the needed worship (W + growth once grown) · P², and whether only
        // shamans count.
        private static bool TryWorshipRule(IWorldView world, int trigger, out int condition, out long people, out long needed, out bool shamans)
        {
            condition = -1;
            people = 1;
            needed = 0;
            shamans = false;
            if (trigger < 0 || trigger >= world.Triggers.Count)
            {
                return false;
            }

            Triggers.CompiledTrigger compiled = world.Triggers[trigger];
            Pieces.PieceContent content = world.Definitions.Content;
            for (int c = 0; c < compiled.Conditions.Length; c++)
            {
                Pieces.CompiledPiece piece = compiled.Conditions[c];
                if (!piece.IsSet || !(content.Registry[piece.Piece] is Triggers.WorshipCondition))
                {
                    continue;
                }

                ReadOnlySpan<int> args = content.Tables.Pool.Slice(piece.Args, piece.ArgCount);
                if (args.Length <= Triggers.WorshipCondition.NeededArg)
                {
                    continue;
                }

                long extra = world.Triggers.State(trigger).Grown ? compiled.Source.Gates.Growth : 0;
                condition = c;
                people = Math.Max(1, args[Triggers.WorshipCondition.PeopleArg]);
                needed = (args[Triggers.WorshipCondition.NeededArg] + extra) * people * people;
                shamans = (Who)args[Triggers.WorshipCondition.WhoArg] == Who.Shaman;
                return true;
            }

            return false;
        }

        /// <summary>
        /// The people <paramref name="site"/>'s info popup lists for <paramref name="tribe"/> (its worship rule's people: only
        /// shamans when it counts only shamans), written into <paramref name="into"/>; 0 when it shows no popup.
        /// </summary>
        public static int ListShown(IWorldView world, EntityId site, TribeId tribe, Span<EntityId> into) =>
            TryReadout(world, site, tribe, out SiteReadout readout) ? ListWorshippers(world, site, tribe, readout.ShamansOnly, into) : 0;

        /// <summary>
        /// Writes into <paramref name="into"/> the people of <paramref name="tribe"/> counted at <paramref name="site"/> (the same
        /// people as <see cref="SiteBindings.Counted"/>: praying or resting at a pray position, or a shaman inside the vault; only
        /// shamans when <paramref name="shamansOnly"/>), in slot order; returns how many. A scan of the units: popups only.
        /// </summary>
        public static int ListWorshippers(IWorldView world, EntityId site, TribeId tribe, bool shamansOnly, Span<EntityId> into)
        {
            if (site.IsNone || tribe.IsNeutral)
            {
                return 0;
            }

            var units = world.Entities.Units;
            int n = 0;
            for (int slot = 0; slot < units.HighWater && n < into.Length; slot++)
            {
                if (!units.IsAliveSlot(slot))
                {
                    continue;
                }

                ref readonly UnitData unit = ref units.Read(slot);
                if (unit.Owner != tribe || unit.Life == Units.UnitLife.Dying || unit.Statuses.Has(Statuses.StatusModifierKind.Ghost))
                {
                    continue;
                }

                bool shaman = world.Definitions.Unit(unit.Definition).Role == UnitRole.Shaman;
                if (shamansOnly && !shaman)
                {
                    continue;
                }

                EntityId at = WorshipActivity.CountsAt(in unit);
                if (at.IsNone && WorshipActivity.IsSealed(in unit))
                {
                    at = unit.Activity.Other; // the shaman walking into, inside or out of the vault
                }
                else if (at.IsNone && shaman && unit.InBuilding)
                {
                    at = unit.Inside; // a shaman put in it
                }

                if (at == site)
                {
                    into[n++] = units.IdAt(slot);
                }
            }

            return n;
        }
    }
}
