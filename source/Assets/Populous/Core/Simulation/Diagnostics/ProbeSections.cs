namespace Populous.Simulation.Diagnostics
{
    /// <summary>
    /// The sections an <see cref="ISimProbe"/> times (plan F18.1 P0.5). Activity handlers take
    /// <see cref="HandlerBase"/> + the activity kind's value.
    /// </summary>
    public static class ProbeSections
    {
        /// <summary>A unit's turn in <c>units.activities</c>, whole (asleep or not).</summary>
        public const int UnitTurn = 0;

        /// <summary>Back on its feet: the activity restarts, return fire.</summary>
        public const int Recovered = 1;

        /// <summary>A ranged unit's recharge.</summary>
        public const int Recharge = 2;

        /// <summary>A spy's disguise checks.</summary>
        public const int Disguise = 3;

        /// <summary>The drowning check.</summary>
        public const int Drowning = 4;

        /// <summary>The automatic guard check (enemy scan).</summary>
        public const int AutoGuard = 5;

        /// <summary>Choosing a new activity (no activity, or one just ended).</summary>
        public const int Select = 6;

        /// <summary>An activity ended: order completed, next one started.</summary>
        public const int Finish = 7;

        /// <summary>The shaman draws worshippers.</summary>
        public const int Worshippers = 8;

        /// <summary>A mover slot in <c>movers.locomotion</c>, whole.</summary>
        public const int Mover = 9;

        /// <summary>Push physics (pushed, spun, off its feet).</summary>
        public const int Push = 10;

        /// <summary>A standing mover settled on changed ground.</summary>
        public const int Settle = 11;

        /// <summary>A moving mover's step.</summary>
        public const int Step = 12;

        /// <summary>A standing mover turning its body.</summary>
        public const int Face = 13;

        /// <summary>An idle mover's periodic check (lost medium, goal reachable again).</summary>
        public const int IdleCheck = 14;

        /// <summary>The step's target: waypoints, refinement, stale route.</summary>
        public const int StepTarget = 15;

        /// <summary>The step's formation place.</summary>
        public const int StepFormation = 16;

        /// <summary>The step's move and slide checks.</summary>
        public const int StepMoveRules = 17;

        /// <summary>The step's arrival.</summary>
        public const int StepArrive = 18;

        /// <summary>The step's slope speed.</summary>
        public const int StepSlope = 19;

        /// <summary>The step's height and the move in the entity store (index included).</summary>
        public const int StepPlace = 20;

        /// <summary>The attack activity's target search (<c>AttackTargets.TryPick</c>).</summary>
        public const int AttackSearch = 21;

        /// <summary>Navigation refresh (plan F18.1 P3): node flags of the touched blocks (<c>NavGrid.Refresh</c>), all layers.</summary>
        public const int NavGrid = 22;

        /// <summary>Navigation refresh: slope costs of the touched blocks.</summary>
        public const int NavSlope = 23;

        /// <summary>Navigation refresh: labelling the touched blocks and finding their links again (<c>NavRegions</c>).</summary>
        public const int NavLabel = 24;

        /// <summary>Navigation refresh: joining the block labels into regions (<c>NavRegions.Join</c>; only when a label changed).</summary>
        public const int NavJoin = 25;

        /// <summary>Navigation refresh: clusters of the touched blocks.</summary>
        public const int NavClusters = 26;

        /// <summary>Navigation refresh: marking the routes through the touched blocks stale.</summary>
        public const int NavStale = 27;

        /// <summary>Navigation refresh: rebuilding the region graph (<c>RegionGraph.RebuildChanged</c>).</summary>
        public const int NavGraph = 28;

        /// <summary>The first handler section; a handler's section is this + its <see cref="Behaviours.ActivityKind.Value"/>.</summary>
        public const int HandlerBase = 32;

        /// <summary>Sections in all (handlers for kinds 0–95).</summary>
        public const int Count = 128;

        private static readonly string[] Names =
        {
            "unit-turn", "recovered", "recharge", "disguise", "drowning", "auto-guard", "select", "finish", "worshippers",
            "mover", "push", "settle", "step", "face", "idle-check", "step.target", "step.formation", "step.move-rules", "step.arrive",
            "step.slope", "step.place", "attack.search", "nav.grid", "nav.slope", "nav.label", "nav.join", "nav.clusters",
            "nav.stale", "nav.graph",
        };

        /// <summary>The section's name for reports (handlers: <c>handler.&lt;kind value&gt;</c>).</summary>
        public static string Name(int section) =>
            section < Names.Length ? Names[section] : section >= HandlerBase ? "handler." + (section - HandlerBase) : "section." + section;
    }
}
