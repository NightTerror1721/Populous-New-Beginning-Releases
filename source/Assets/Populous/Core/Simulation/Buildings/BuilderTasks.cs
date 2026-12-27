using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Buildings
{
    /// <summary>
    /// The coordinator's hand-out. On a plan the needs run side by side: one fetcher while the plan holds less than its
    /// <c>startWoodUnits</c>, the flatten crew (<c>flattenBuilders</c>), the clearers (half that when a tree is on the body,
    /// else one), one builder to move own people off; the others wait at spots around it, or, once only wood and their own
    /// stepping off are left, step off and get ready (the original's need 6). Under construction (or repair) up to
    /// <c>fetchSharePercent</c> of the crew (at least one, never more than the units missing) fetches and the rest hammers. A
    /// builder keeps its task while that task still has room, so tasks do not flap between surveys; join order decides the
    /// rest. While damage's repair delay runs (state 7, its last step from 1) nobody fetches. No allocation.
    /// </summary>
    public static class BuilderTasks
    {
        /// <summary>Gives every builder of the building in <paramref name="slot"/> its task for <paramref name="survey"/>.</summary>
        public static void Assign(World world, int slot, in SiteSurveyResult survey)
        {
            BuildingRosters rosters = world.Rosters;
            int count = rosters.Count(slot, RosterKind.Builders);
            if (count == 0)
            {
                return;
            }

            ref BuildingData building = ref world.Entities.Buildings.AtSlot(slot);
            ref readonly BuildingStats stats = ref world.Definitions.Building(building.Definition);
            bool plan = building.Phase == BuildingPhase.Plan;
            SiteRules rules = world.Definitions.Source.Economy.Sites;
            int fetch;
            if (building.RepairDelay > 1)
            {
                fetch = 0;
            }
            else if (plan)
            {
                fetch = building.Wood < stats.Definition.StartWoodUnits ? 1 : 0;
            }
            else
            {
                int share = System.Math.Max(1, count * rules.FetchSharePercent / 100);
                fetch = System.Math.Min(share, System.Math.Max(0, stats.WoodCost - building.Wood));
            }

            int level = plan && survey.LevelPoints > 0 ? System.Math.Max(1, stats.Definition.FlattenBuilders) : 0;
            int clear = !plan || survey.ClearTargets == 0 ? 0 : survey.Trees > 0 ? System.Math.Max(1, stats.Definition.FlattenBuilders / 2) : 1;
            int move = plan && survey.OwnPeople > 0 ? 1 : 0;
            BuilderTask rest = RestOf(in building, survey.Clear);

            // First pass: keep a task that still has room.
            for (int i = 0; i < count; i++)
            {
                BuilderTask task = rosters.TaskAt(slot, i);
                if (task == BuilderTask.FetchWood && fetch > 0)
                {
                    fetch--;
                }
                else if (task == BuilderTask.Level && level > 0)
                {
                    level--;
                }
                else if (task == BuilderTask.Clear && clear > 0)
                {
                    clear--;
                }
                else if (task == BuilderTask.MovePeople && move > 0)
                {
                    move--;
                }
                else
                {
                    rosters.SetTask(slot, i, BuilderTask.None);
                }
            }

            // Second pass: the others, in the original's order.
            for (int i = 0; i < count; i++)
            {
                if (rosters.TaskAt(slot, i) != BuilderTask.None)
                {
                    continue;
                }

                BuilderTask task;
                if (fetch > 0)
                {
                    task = BuilderTask.FetchWood;
                    fetch--;
                }
                else if (level > 0)
                {
                    task = BuilderTask.Level;
                    level--;
                }
                else if (clear > 0)
                {
                    task = BuilderTask.Clear;
                    clear--;
                }
                else if (move > 0)
                {
                    task = BuilderTask.MovePeople;
                    move--;
                }
                else
                {
                    task = rest;
                }

                rosters.SetTask(slot, i, task);
            }

            // Around and work swap with the phase and readiness.
            for (int i = 0; i < count; i++)
            {
                BuilderTask task = rosters.TaskAt(slot, i);
                if ((task == BuilderTask.Around || task == BuilderTask.Work) && task != rest)
                {
                    rosters.SetTask(slot, i, rest);
                }
            }
        }

        /// <summary>
        /// What a builder with no other task does: under construction, hammer; on a plan, wait at a spot, or step off and get
        /// ready once the site is <paramref name="clear"/> (only wood and the builders' own stepping off left).
        /// </summary>
        public static BuilderTask RestOf(in BuildingData building, bool clear) =>
            building.Phase != BuildingPhase.Plan ? BuilderTask.Work : clear ? BuilderTask.Around : BuilderTask.Work;

        /// <summary>The same from the needs of the last survey.</summary>
        public static BuilderTask RestOf(in BuildingData building) =>
            RestOf(in building, (building.SiteNeeds & ~(SiteNeeds.Wood | SiteNeeds.Builders)) == SiteNeeds.None);
    }
}
