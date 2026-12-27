using Populous.AI.Squads;
using Populous.Core.Identity;
using Populous.Core.Spatial;

namespace Populous.AI.Ports
{
    /// <summary>What other managers ask of the Spells manager: charges, casts and attack spell plans.</summary>
    public interface ISpellPlanner
    {
        /// <summary>True if the tribe can ever have <paramref name="spell"/> (known, or charges held).</summary>
        bool CanHave(in AiContext context, int spell);

        /// <summary>True when a charge of <paramref name="spell"/> is held.</summary>
        bool HoldsCharge(in AiContext context, int spell);

        /// <summary>Ticks the tribe's income takes to pay one <paramref name="spell"/>.</summary>
        long ManaTicks(in AiContext context, int spell);

        /// <summary>Ticks until a charge of <paramref name="spell"/> is ready (0 when held).</summary>
        long TicksToCharge(in AiContext context, int spell);

        /// <summary>True for a buff spell (cast on own units).</summary>
        bool IsBuff(int spell);

        /// <summary>Asks for <paramref name="charges"/> of <paramref name="spell"/> by <paramref name="byTick"/> (0 charges drops the wish).</summary>
        bool Want(int spell, int charges, long byTick, long value, AiModuleId source);

        /// <summary>True when the tribe cast within <paramref name="ticks"/>, an enemy is near <paramref name="at"/> and she holds a
        /// charge of an attack spell that Choose may spend: castInitiative keeps her out instead of walking home idle.</summary>
        bool KeepsShamanOut(in AiContext context, WorldCoord at, long ticks);

        /// <summary>Casts <paramref name="spell"/> at <paramref name="point"/> with the shaman now, if she may be taken.</summary>
        bool CastFor(in AiContext context, int spell, WorldCoord point);

        /// <summary>True while the shaman, near the target of a <paramref name="squad"/> she goes with, still holds big charges to empty there.</summary>
        bool Unloads(in AiContext context, in Squad squad);

        /// <summary>True while the shaman, by herself at an enemy base, empties the big charges she holds.</summary>
        bool IsOnSortie(in AiContext context);

        /// <summary>The opening spell of an attack on <paramref name="target"/> leaving at <paramref name="departure"/>.</summary>
        bool PlanOpener(in AiContext context, WorldCoord target, long departure, out int opener);

        /// <summary>The opening spell, aimed at <paramref name="heart"/> when it pays more there.</summary>
        bool PlanOpener(in AiContext context, WorldCoord target, WorldCoord heart, long departure, out int opener, out WorldCoord aim);

        /// <summary>Magic style: wants a charge of the best opener at <paramref name="target"/> chargeable within spellSaving (false when off or none).</summary>
        bool PlanSavedOpener(in AiContext context, WorldCoord target, out int opener);

        /// <summary>The support spells (bit per spell) a force of <paramref name="count"/> gets for an attack.</summary>
        long PlanSupport(in AiContext context, WorldCoord target, EntityId[] force, int count, long defence, int budget, long departure);
    }
}
