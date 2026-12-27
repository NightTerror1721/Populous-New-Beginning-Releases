using System;
using Populous.Core.Identity;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Visibility
{
    /// <summary>
    /// What each tribe remembers of the land it does not see now, read only (plan F13.12 PR C; the grey fog draws it): ground
    /// heights, buildings and scenery as they were when the tribe last saw their cell. A cell it sees now has no records: there
    /// the live world is what it knows.
    /// </summary>
    public interface ITribeMemoryView
    {
        /// <summary>Bumped by every change of any tribe's memory.</summary>
        int Version { get; }

        /// <summary>True when <paramref name="tribe"/> plays and so remembers.</summary>
        bool Remembers(TribeId tribe);

        /// <summary>True when <paramref name="tribe"/> is shown the cell now, as of the last refresh (the records are of the others).</summary>
        bool IsShown(TribeId tribe, int cellIndex);

        /// <summary>
        /// The heights <paramref name="tribe"/> remembers, one a grid point; valid for the points none of whose cells it is shown.
        /// Empty for a tribe that does not remember.
        /// </summary>
        ReadOnlySpan<ushort> Heights(TribeId tribe);

        /// <summary>The buildings <paramref name="tribe"/> remembers, or null for a tribe that does not remember.</summary>
        MemoryRecords<BuildingData> Buildings(TribeId tribe);

        /// <summary>The scenery <paramref name="tribe"/> remembers, or null for a tribe that does not remember.</summary>
        MemoryRecords<SceneryData> Scenery(TribeId tribe);
    }
}
