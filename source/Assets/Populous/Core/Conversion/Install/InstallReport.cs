using System;
using System.Collections.Generic;

namespace Populous.Conversion.Install
{
    /// <summary>What <see cref="InstallProbe"/> found in a folder.</summary>
    public sealed class InstallReport
    {
        /// <summary>A report.</summary>
        public InstallReport(InstallState state, string edition, bool hasPatch15, IReadOnlyList<string> missing)
        {
            State = state;
            Edition = edition ?? throw new ArgumentNullException(nameof(edition));
            HasPatch15 = hasPatch15;
            Missing = missing ?? throw new ArgumentNullException(nameof(missing));
        }

        /// <summary>What the folder is.</summary>
        public InstallState State { get; }

        /// <summary>The shop it comes from: "gog", "steam", "epic", or "other" when nothing says it.</summary>
        public string Edition { get; }

        /// <summary>True when it has the community's 1.5 patch.</summary>
        public bool HasPatch15 { get; }

        /// <summary>The files it lacks (<see cref="InstallState.Incomplete"/>) or the one that cannot be read (<see cref="InstallState.Unreadable"/>).</summary>
        public IReadOnlyList<string> Missing { get; }
    }
}
