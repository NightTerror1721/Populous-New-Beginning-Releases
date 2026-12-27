using Populous.Core.Identity;
using Populous.Simulation.Entities;
using Populous.Simulation.Statuses;

namespace Populous.Presentation.People
{
    /// <summary>
    /// How a person shows to a viewing tribe: the viewer's own invisible people and ghosts are drawn faint; another tribe's
    /// invisible person is not drawn and its ghosts look like anyone. A neutral viewer sees every one as its own.
    /// </summary>
    public static class PersonVisibility
    {
        /// <summary>True when <paramref name="viewer"/> does not see <paramref name="unit"/> at all.</summary>
        public static bool IsHidden(in UnitData unit, TribeId viewer) =>
            unit.Statuses.Has(StatusModifierKind.HiddenFromOthers) && !SeesAsOwn(in unit, viewer);

        /// <summary>True when <paramref name="viewer"/> sees <paramref name="unit"/> faint.</summary>
        public static bool IsFaint(in UnitData unit, TribeId viewer) =>
            SeesAsOwn(in unit, viewer) && (unit.Statuses.Has(StatusModifierKind.HiddenFromOthers) || unit.Statuses.Has(StatusModifierKind.Ghost));

        private static bool SeesAsOwn(in UnitData unit, TribeId viewer) => viewer.IsNeutral || unit.Owner == viewer;
    }
}
