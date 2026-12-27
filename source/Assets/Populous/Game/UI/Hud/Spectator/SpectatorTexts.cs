using System;
using System.Collections.Generic;
using System.Globalization;
using Populous.Core.Identity;
using Populous.Data.AI;
using Populous.Data.Definitions;
using Populous.Data.Spectator;
using Populous.Simulation;
using Populous.Spectator;
using Populous.UI.Text;

namespace Populous.UI.Hud.Spectator
{
    /// <summary>
    /// The spectator overlay's texts (plan F19.7 P8, P11): a feed line from its kind (<c>ui.spectator.feed.&lt;kind&gt;</c>,
    /// with <c>{0}</c> the tribe, <c>{1}</c> the other tribe and <c>{2}</c> the spell or building; <c>.alone</c> when there is
    /// no other tribe), the director's mode and why it shows what it shows. Spell and building names are the panel buttons'
    /// tooltips up to their colon. Strings are made only when asked; the views ask only when what they show changed.
    /// </summary>
    public sealed class SpectatorTexts
    {
        /// <summary>Prefix of the feed lines' keys.</summary>
        public const string FeedPrefix = "ui.spectator.feed.";

        /// <summary>Suffix of a feed line's key without another tribe.</summary>
        public const string AloneSuffix = ".alone";

        /// <summary>Prefix of the shot reasons by hotspot group (<c>ui.spectator.group.&lt;group&gt;</c>, <c>{0}</c> the tribe).</summary>
        public const string GroupPrefix = "ui.spectator.group.";

        /// <summary>The kinds whose line names another tribe when there is one (<c>{1}</c>).</summary>
        private static readonly HashSet<string> WithOther = new HashSet<string>(StringComparer.Ordinal)
        {
            InterestKinds.Battle, InterestKinds.BattleJoined, InterestKinds.BuildingDestroyed, InterestKinds.ShamanDied,
            InterestKinds.AttackLaunched, InterestKinds.LeadChange,
        };

        /// <summary>Prefix of the AI plan lines (plan F19.7 P10): <c>ui.spectator.plan.goal.&lt;goal&gt;</c>, {0} target tribe.</summary>
        public const string PlanGoalPrefix = "ui.spectator.plan.goal.";

        /// <summary>Goal ids by <see cref="AiGoal"/> (text keys <see cref="PlanGoalPrefix"/> + id).</summary>
        public static readonly string[] GoalIds =
        {
            "grow", "expand", "tech", "defend", "harass", "attack", "convert", "terrain-war", "turtle", "give-up",
        };

        private static readonly TextKey[] GoalKeys = BuildGoalKeys();

        /// <summary>A plan line with waves on the way: {0} the goal's line, {1} people marching.</summary>
        public static readonly TextKey PlanMarching = TextKey.Ui("ui.spectator.plan.marching");

        /// <summary>The spell being charged: {0} its name.</summary>
        public static readonly TextKey PlanCharging = TextKey.Ui("ui.spectator.plan.charging");

        /// <summary>No goal yet.</summary>
        public static readonly TextKey PlanNone = TextKey.Ui("ui.spectator.plan.none");

        /// <summary>The tribe has no AI or it is off.</summary>
        public static readonly TextKey PlanOff = TextKey.Ui("ui.spectator.plan.off");

        /// <summary>The AI sleeps until woken.</summary>
        public static readonly TextKey PlanDormant = TextKey.Ui("ui.spectator.plan.dormant");

        /// <summary>The AI surrendered.</summary>
        public static readonly TextKey PlanSurrendered = TextKey.Ui("ui.spectator.plan.surrendered");

        /// <summary>The tribe is out.</summary>
        public static readonly TextKey PlanDefeated = TextKey.Ui("ui.spectator.plan.defeated");

        /// <summary>The tribe card's numbers: {0} braves, {1} soldiers, {2} buildings, {3} mana.</summary>
        public static readonly TextKey CardStats = TextKey.Ui("ui.spectator.card.stats");

        /// <summary>The Tab screen's title: {0} the match time.</summary>
        public static readonly TextKey StatsTitle = TextKey.Ui("ui.spectator.stats.title");

        /// <summary>The Tab screen's column heads, in <see cref="StatsColumns"/> order.</summary>
        public static readonly TextKey[] StatsHeads =
        {
            TextKey.Ui("ui.spectator.stats.tribe"), TextKey.Ui("ui.spectator.stats.people"), TextKey.Ui("ui.spectator.stats.soldiers"),
            TextKey.Ui("ui.spectator.stats.buildings"), TextKey.Ui("ui.spectator.stats.mana"), TextKey.Ui("ui.spectator.stats.spells"),
            TextKey.Ui("ui.spectator.stats.kills"), TextKey.Ui("ui.spectator.stats.losses"), TextKey.Ui("ui.spectator.stats.converts"),
        };

        /// <summary>Columns of the Tab screen's table (tribe + 8 numbers).</summary>
        public const int StatsColumns = 9;

        /// <summary>The end summary's title with a winner: {0} the tribe, {1} the match time.</summary>
        public static readonly TextKey SummaryWon = TextKey.Ui("ui.spectator.summary.won");

        /// <summary>The end summary's title without one: {0} the match time.</summary>
        public static readonly TextKey SummaryOver = TextKey.Ui("ui.spectator.summary.over");

        /// <summary>The end summary's top moments heading.</summary>
        public static readonly TextKey SummaryMoments = TextKey.Ui("ui.spectator.summary.moments");

        /// <summary>Awards: {0} tribe, {1} count; most kills, most spells, most converted.</summary>
        public static readonly TextKey[] Awards =
        {
            TextKey.Ui("ui.spectator.award.kills"), TextKey.Ui("ui.spectator.award.spells"), TextKey.Ui("ui.spectator.award.converts"),
        };

        /// <summary>The match time of <paramref name="ticks"/> game ticks: m:ss, or h:mm:ss from an hour.</summary>
        public static string Clock(long ticks, int ticksPerSecond)
        {
            long seconds = Math.Max(0, ticks) / Math.Max(1, ticksPerSecond);
            long h = seconds / 3600;
            long m = (seconds / 60) % 60;
            long sec = seconds % 60;
            if (h > 0)
            {
                return h.ToString(CultureInfo.InvariantCulture) + ":" + m.ToString("00", CultureInfo.InvariantCulture) + ":"
                    + sec.ToString("00", CultureInfo.InvariantCulture);
            }

            return m.ToString(CultureInfo.InvariantCulture) + ":" + sec.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>The tribe card's empty spell row.</summary>
        public static readonly TextKey CardNoSpells = TextKey.Ui("ui.spectator.card.nospells");

        /// <summary>Director on, driving.</summary>
        public static readonly TextKey ModeAuto = TextKey.Ui("ui.spectator.mode.auto");

        /// <summary>The player drives the camera; the director waits.</summary>
        public static readonly TextKey ModeManual = TextKey.Ui("ui.spectator.mode.manual");

        /// <summary>Director off (key D).</summary>
        public static readonly TextKey ModeOff = TextKey.Ui("ui.spectator.mode.off");

        /// <summary><c>{0}</c> seconds before the director drives again.</summary>
        public static readonly TextKey Returns = TextKey.Ui("ui.spectator.badge.returns");

        /// <summary>Locked to tribe <c>{0}</c>.</summary>
        public static readonly TextKey Locked = TextKey.Ui("ui.spectator.badge.locked");

        /// <summary>Locked to tribe <c>{0}</c> and seen through its fog of war.</summary>
        public static readonly TextKey SeesAs = TextKey.Ui("ui.spectator.badge.sight");

        /// <summary>Touring: <c>{0}</c>'s base.</summary>
        public static readonly TextKey Tour = TextKey.Ui("ui.spectator.shot.tour");

        /// <summary>Nothing to show and no base to visit.</summary>
        public static readonly TextKey Nothing = TextKey.Ui("ui.spectator.shot.none");

        /// <summary>The free camera line (director off).</summary>
        public static readonly TextKey Free = TextKey.Ui("ui.spectator.shot.free");

        /// <summary>A feed line's tooltip.</summary>
        public static readonly TextKey FeedTip = TextKey.Ui("ui.spectator.feed.tip");

        /// <summary>A tribe cell's tooltip: <c>{0}</c> name, <c>{1}</c> braves, <c>{2}</c> soldiers, <c>{3}</c> buildings, <c>{4}</c> charged spells, <c>{5}</c> mana.</summary>
        public static readonly TextKey StripTip = TextKey.Ui("ui.spectator.strip.tip");

        private readonly ITextSource _text;

        /// <summary>Texts from <paramref name="text"/>.</summary>
        public SpectatorTexts(ITextSource text)
        {
            _text = text;
        }

        /// <summary>The text source (its version moves on a language switch).</summary>
        public int Version => _text != null ? _text.Version : 0;

        /// <summary>Text <paramref name="key"/> (the key itself without a source).</summary>
        public string Get(TextKey key) => _text != null ? _text.Get(key) : key.ToString();

        /// <summary>Tribe <paramref name="tribe"/>'s colour name (<c>ui.tribe.N</c>).</summary>
        public string Tribe(TribeId tribe) => TribeNames.IsPlayable(tribe.Raw) ? Get(TribeNames.Colour(tribe.Raw)) : string.Empty;

        /// <summary>The match's tribal names; classic until a match is shown.</summary>
        public MatchTribalNames TribalNames { get; set; } = MatchTribalNames.Classic;

        /// <summary>Tribe <paramref name="tribe"/>'s tribal name in this match (<see cref="MatchTribalNames"/>).</summary>
        public string Tribal(TribeId tribe) => (TribalNames ?? MatchTribalNames.Classic).Get(tribe.Raw, _text) ?? string.Empty;

        /// <summary>The key of a tribe's colour name.</summary>
        public static TextKey TribeKey(TribeId tribe) => TribeNames.Colour(tribe.Raw);

        /// <summary>The feed line of <paramref name="entry"/> (kinds of <paramref name="catalog"/>, names from <paramref name="world"/>).</summary>
        public string Line(in SpectatorLogEntry entry, SpectatorCatalog catalog, IWorldView world)
        {
            if (catalog == null || (uint)entry.Kind >= (uint)catalog.Kinds.Count)
            {
                return string.Empty;
            }

            string kind = catalog.Kinds[entry.Kind].Id;
            bool alone = entry.Other.IsNeutral || entry.Other == entry.Tribe;
            string suffix = alone && WithOther.Contains(kind) ? AloneSuffix : string.Empty;
            string key = FeedPrefix + kind + suffix;
            string detail;
            if (kind == InterestKinds.DevIncident)
            {
                detail = IncidentName != null ? IncidentName(entry.Detail) : string.Empty; // F19.7 P16: the league's kind name
            }
            else
            {
                detail = Detail(kind, entry.Detail, world);
            }

            return Format(Get(TextKey.Ui(key)), Tribe(entry.Tribe), alone ? string.Empty : Tribe(entry.Other), detail);
        }

        /// <summary>The name of a league incident's kind (development mode, plan F19.7 P16), or null when none is shown.</summary>
        public Func<int, string> IncidentName { get; set; }

        /// <summary>The plan line of an AI (plan F19.7 P10): what it wants, and how many march when waves are on the way.</summary>
        public string Plan(in AiPlan plan)
        {
            string line;
            switch (plan.Stance)
            {
                case AiPlanStance.Off:
                    return Get(PlanOff);
                case AiPlanStance.Defeated:
                    return Get(PlanDefeated);
                case AiPlanStance.Dormant:
                    return Get(PlanDormant);
                case AiPlanStance.Surrendered:
                    line = Get(PlanSurrendered);
                    break;
                default:
                    line = plan.HasGoal && (int)plan.Goal < GoalKeys.Length
                        ? Format(Get(GoalKeys[(int)plan.Goal]), Tribe(plan.Target))
                        : Get(PlanNone);
                    break;
            }

            if (plan.Marching <= 0)
            {
                return line;
            }

            string marching = plan.Marching.ToString(CultureInfo.InvariantCulture);
            return Format(Get(PlanMarching), line, marching);
        }

        /// <summary>The spell an AI charges (empty when none).</summary>
        public string Charging(in AiPlan plan, IWorldView world)
        {
            if (plan.Stance != AiPlanStance.Playing && plan.Stance != AiPlanStance.Surrendered)
            {
                return string.Empty;
            }

            string spell = Detail(InterestKinds.Spell, plan.Charging, world);
            return spell.Length == 0 ? string.Empty : Format(Get(PlanCharging), spell);
        }

        /// <summary>The shot reason of a hotspot of group <paramref name="groupId"/> about <paramref name="tribe"/> (no feed line for it).</summary>
        public string Group(string groupId, TribeId tribe) =>
            Format(Get(TextKey.Ui(GroupPrefix + (groupId ?? string.Empty))), Tribe(tribe), string.Empty, string.Empty);

        /// <summary><paramref name="format"/> with up to three names; a malformed text is shown as it is.</summary>
        public static string Format(string format, string a, string b = "", string c = "")
        {
            if (string.IsNullOrEmpty(format) || format.IndexOf('{') < 0)
            {
                return format ?? string.Empty;
            }

            try
            {
                return string.Format(CultureInfo.InvariantCulture, format, a, b, c);
            }
            catch (FormatException)
            {
                return format;
            }
        }

        /// <summary>A button tooltip's name part: the text before its colon (<c>"Blast: select…"</c> → <c>"Blast"</c>).</summary>
        public static string NameOf(string tooltip)
        {
            if (string.IsNullOrEmpty(tooltip))
            {
                return string.Empty;
            }

            int colon = tooltip.IndexOf(':');
            return (colon > 0 ? tooltip.Substring(0, colon) : tooltip).Trim();
        }

        private string Detail(string kind, int detail, IWorldView world)
        {
            GameDefinitions source = world?.Definitions?.Source;
            if (detail < 0 || source == null)
            {
                return string.Empty;
            }

            if (kind == InterestKinds.Spell)
            {
                IReadOnlyList<SpellDefinition> spells = source.Spells;
                return detail < spells.Count ? NameOf(Get(PanelTooltipTexts.Spell(spells[detail].Id))) : string.Empty;
            }

            IReadOnlyList<BuildingDefinition> buildings = source.Buildings;
            return detail < buildings.Count ? NameOf(Get(PanelTooltipTexts.Building(buildings[detail].Id))) : string.Empty;
        }

        private static TextKey[] BuildGoalKeys()
        {
            var keys = new TextKey[GoalIds.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = TextKey.Ui(PlanGoalPrefix + GoalIds[i]);
            }

            return keys;
        }
    }
}
