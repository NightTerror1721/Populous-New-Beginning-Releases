using System;
using Populous.Conversion.Pack;

namespace Populous.Conversion.Install
{
    /// <summary>A folder and what was found in it.</summary>
    public sealed class InstallCopy
    {
        /// <summary>The copy in <paramref name="folder"/>.</summary>
        public InstallCopy(string folder, InstallReport report)
        {
            Folder = folder ?? throw new ArgumentNullException(nameof(folder));
            Report = report ?? throw new ArgumentNullException(nameof(report));
        }

        /// <summary>Its root folder.</summary>
        public string Folder { get; }

        /// <summary>What it is.</summary>
        public InstallReport Report { get; }

        /// <summary>True when the import can use it.</summary>
        public bool IsComplete => Report.State == InstallState.Complete;

        /// <summary>How the pack made of it names it.</summary>
        public PackSource Source => new PackSource(Report.Edition, Report.HasPatch15);
    }
}
