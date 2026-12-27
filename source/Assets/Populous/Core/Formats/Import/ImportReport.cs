using System.Collections.Generic;
using Populous.Formats.Levels;

namespace Populous.Formats.Import
{
    /// <summary>
    /// What an import did not translate one to one: warnings (a value taken from a default, a record skipped) and the
    /// original constants no field uses yet. Nothing is guessed silently; the editor shows the report and the tests
    /// check it.
    /// </summary>
    public sealed class ImportReport
    {
        private readonly List<string> _warnings = new List<string>();
        private readonly List<string> _unusedConstants = new List<string>();
        private readonly List<OriginalObject> _unmapped = new List<OriginalObject>();
        private readonly List<string> _missingDefinitions = new List<string>();
        private readonly int[] _outcomes = new int[4];

        /// <summary>Warnings in the order they were raised.</summary>
        public IReadOnlyList<string> Warnings => _warnings;

        /// <summary>Names of <c>constant.dat</c> that no definition field reads, in file order.</summary>
        public IReadOnlyList<string> UnusedConstants => _unusedConstants;

        /// <summary>Object records no table row knows, in file order.</summary>
        public IReadOnlyList<OriginalObject> Unmapped => _unmapped;

        /// <summary>Definition ids a placement uses that the game definitions do not have ("unit brave"…), distinct.</summary>
        public IReadOnlyList<string> MissingDefinitions => _missingDefinitions;

        /// <summary>How many records had <paramref name="outcome"/>.</summary>
        public int Count(TranslationOutcome outcome) => _outcomes[(int)outcome];

        /// <summary>Counts one record with <paramref name="outcome"/>.</summary>
        public void Record(TranslationOutcome outcome) => _outcomes[(int)outcome]++;

        /// <summary>Records an object no row knows (and counts it).</summary>
        public void AddUnmapped(in OriginalObject record, string why)
        {
            _unmapped.Add(record);
            Record(TranslationOutcome.Unmapped);
            Warn(record + ": " + why);
        }

        /// <summary>Records a definition id that the definitions lack.</summary>
        public void AddMissingDefinition(string kindAndId)
        {
            if (!_missingDefinitions.Contains(kindAndId))
            {
                _missingDefinitions.Add(kindAndId);
            }
        }

        /// <summary>Adds a warning.</summary>
        public void Warn(string message) => _warnings.Add(message);

        /// <summary>Records a constant that no field reads.</summary>
        public void AddUnusedConstant(string name)
        {
            if (!_unusedConstants.Contains(name))
            {
                _unusedConstants.Add(name);
            }
        }
    }
}
