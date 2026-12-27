using Populous.AI.Operations;
using Populous.AI.Tasks;

namespace Populous.AI
{
    /// <summary>
    /// What a Lua script (F15.22) and the console may change in a tribe's AI: switches, strategy mode, parameters on the
    /// script layer and task cancellation. Changes apply at once and are part of the AI's state (hashed).
    /// </summary>
    public interface IAiControl
    {
        /// <summary>The whole AI of the tribe on or off (off cancels its tasks and frees its units).</summary>
        bool Enabled { get; set; }

        /// <summary>Who chooses the goals.</summary>
        StrategyMode Strategy { get; set; }

        /// <summary>True when the module exists and is on.</summary>
        bool IsModuleEnabled(AiModuleId module);

        /// <summary>Switches a module (its running tasks go on unless cancelled); false when the tribe has no such module.</summary>
        bool SetModuleEnabled(AiModuleId module, bool enabled);

        /// <summary>Value in force of parameter <paramref name="index"/> (a ticks parameter in ticks of the match).</summary>
        int GetParameter(int index);

        /// <summary>
        /// Sets parameter <paramref name="index"/> on the script layer (clamped; a ticks parameter given in ticks of the match);
        /// returns the value in force.
        /// </summary>
        int SetParameter(int index, int value);

        /// <summary>Goes back one layer for parameter <paramref name="index"/>.</summary>
        void ResetParameter(int index);

        /// <summary>Cancels a live task; false when it is not live.</summary>
        bool CancelTask(AiTaskId task);

        /// <summary>
        /// Adds a script's defence post (posts plan D4): the AI staffs it like its own. Returns its id, 0 when the spec is
        /// not valid (no units, a tower that is not own, cells off the map) or the plan is full.
        /// </summary>
        int AddPost(in AiPostSpec spec);

        /// <summary>Changes a post's cells, units, mode, relevance and lock (its kind and tower stay); false when there is none.</summary>
        bool SetPost(int id, in AiPostSpec spec);

        /// <summary>Removes a post, the AI's own too; its units are free again. False when there is none.</summary>
        bool RemovePost(int id);

        /// <summary>
        /// Launches a script's attack now (Lua <c>ai:attack</c>) on foot with the free soldiers the AI would take. Returns its
        /// task, <see cref="AiTaskId.None"/> when refused (no base, no known or walkable target, nobody free).
        /// </summary>
        AiTaskId Attack(in AiAttackSpec spec);

        /// <summary>A live attack's doctrine, state and people; false when <paramref name="task"/> has no squad, it ended or it is not an attack.</summary>
        bool TryGetAttackState(AiTaskId task, out Squads.SquadRole doctrine, out Squads.SquadState state, out int units);

        /// <summary>The state of post <paramref name="id"/>; false when there is none.</summary>
        bool TryGetPostState(int id, out AiPostState state, out int held);

        /// <summary>
        /// Adds a build zone (Lua <c>ai.base:addZone</c>): the AI never places a building body in a Forbid zone and ranks the
        /// listed spots inside a Prefer zone first (within the build radius). Returns its id, 0 when the spec is not valid
        /// (radius 1-32) or 8 are in use.
        /// </summary>
        int AddBuildZone(in Operations.AiBuildZoneSpec spec);

        /// <summary>Removes build zone <paramref name="id"/>; false when there is none.</summary>
        bool RemoveBuildZone(int id);
    }
}
