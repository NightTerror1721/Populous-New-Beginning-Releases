using System;
using Populous.AI.Knowledge;
using Populous.AI.Operations;
using Populous.AI.Squads;
using Populous.AI.Strategy;
using Populous.AI.Tactics;
using Populous.AI.Tasks;
using Populous.Data.AI;
using Populous.Data.Definitions;

namespace Populous.AI.Inspection
{
    /// <summary>
    /// The inspector's text keys for enum values (<c>ai.goal.Attack</c>, <c>ai.task.Build</c> …), made once so that filling a
    /// sheet never builds a string. Translations live in the <c>Ui</c> table.
    /// </summary>
    internal static class AiInspectorKeys
    {
        public static readonly string[] Goals = Of("ai.goal.", typeof(AiGoal));
        public static readonly string[] Postures = Of("ai.posture.", typeof(Posture));
        public static readonly string[] Picks = Of("ai.pick.", typeof(TargetPick));
        public static readonly string[] TaskKinds = Of("ai.task.", typeof(AiTaskKind));
        public static readonly string[] Classes = Of("ai.class.", typeof(AiPriorityClass));
        public static readonly string[] Statuses = Of("ai.status.", typeof(AiTaskStatus));
        public static readonly string[] Fails = Of("ai.fail.", typeof(AiFailReason));
        public static readonly string[] SquadRoles = Of("ai.squad.", typeof(SquadRole));
        public static readonly string[] SquadStates = Of("ai.squadState.", typeof(SquadState));
        public static readonly string[] Threats = Of("ai.threat.", typeof(ThreatKind));
        public static readonly string[] Scarcities = Of("ai.wood.", typeof(WoodScarcity));
        public static readonly string[] Roles = Of("ai.role.", typeof(UnitRole));
        public static readonly string[] Modes = Of("ai.mode.", typeof(AttackMode));
        public static readonly string[] TerrainUses = Of("ai.terrain.", typeof(TerrainUse));
        public static readonly string[] TerrainPhases = Of("ai.terrainPhase.", typeof(TerrainPlanPhase));
        public static readonly string[] Waits = Of("ai.wait.", typeof(AiWait));
        public static readonly string[] Reactions = Of("ai.reaction.", typeof(AttackReaction));
        public static readonly string[] Awakenings = Of("ai.awaken.", typeof(AiAwakenTrigger));
        public static readonly string[] Outcomes = Of("ai.outcome.", typeof(TacticOutcome));
        public static readonly string[] PostKinds = Of("ai.post.", typeof(DefencePostKind));
        public static readonly string[] Layers = { "ai.layer.default", "ai.layer.character", "ai.layer.skill", "ai.layer.tactic", "ai.layer.level", "ai.layer.script" };
        public static readonly string[] Sections = Of("ai.section.", typeof(AiInspectorSection));
        public static readonly string[] TaskFilters = Of("ai.taskFilter.", typeof(AiTaskFilter));
        public static readonly string[] LogFilters = Of("ai.logFilter.", typeof(AiLogFilter));
        public static readonly string[] Overlays = { "ai.overlay.off", "ai.overlay.influence", "ai.overlay.tasks", "ai.overlay.plan" };
        public static readonly string[] OverlayLayers = { "ai.influence.control", "ai.influence.own", "ai.influence.enemy", "ai.influence.threat", "ai.influence.danger", "ai.influence.value", "ai.influence.enemyValue" };

        /// <summary>Key of <paramref name="value"/> in <paramref name="keys"/>; null when out of range.</summary>
        public static string Get(string[] keys, int value) => value >= 0 && value < keys.Length ? keys[value] : null;

        // prefix + name for every value, indexed by the value (gaps stay null).
        private static string[] Of(string prefix, Type type)
        {
            Array values = Enum.GetValues(type);
            int max = 0;
            foreach (object value in values)
            {
                max = Math.Max(max, Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture));
            }

            var keys = new string[max + 1];
            foreach (object value in values)
            {
                keys[Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture)] = prefix + Enum.GetName(type, value);
            }

            return keys;
        }
    }
}
