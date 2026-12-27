using System;
using System.Collections.Generic;
using Populous.Conversion.Models.Styles;
using Populous.Conversion.People;
using Populous.Formats.Models;

namespace Populous.Conversion.Pack
{
    /// <summary>What the steps of one import read: the player's copy, what the game brings, and the conversions more than one step needs.</summary>
    public sealed class ConversionSources
    {
        private readonly List<string> _notes = new List<string>();
        private readonly Lazy<PeopleConverter> _people;
        private readonly Lazy<OriginalModelBank> _styles;

        /// <summary>Sources over <paramref name="files"/>, with <paramref name="supplement"/> for what it lacks.</summary>
        public ConversionSources(IOriginalFiles files, GameSupplement supplement = null)
        {
            Files = files ?? throw new ArgumentNullException(nameof(files));
            Supplement = supplement ?? GameSupplement.None;
            _people = new Lazy<PeopleConverter>(() => PeopleConverter.Read(files, Supplement.ModernShamans));
            _styles = new Lazy<OriginalModelBank>(() => BuildingStyleConverter.Convert(files).ToBank());
        }

        /// <summary>The player's copy.</summary>
        public IOriginalFiles Files { get; }

        /// <summary>What the game brings for a copy that lacks it.</summary>
        public GameSupplement Supplement { get; }

        /// <summary>The people's clips (made on first use).</summary>
        public PeopleConverter People => _people.Value;

        /// <summary>The models of building styles 5 … 8 (made on first use).</summary>
        public OriginalModelBank BuildingStyles => _styles.Value;

        /// <summary>What the steps found missing or left out, for the log.</summary>
        public IReadOnlyList<string> Notes => _notes;

        /// <summary>Adds a note.</summary>
        public void Note(string note) => _notes.Add(note);

        /// <summary>Adds notes.</summary>
        public void Note(IEnumerable<string> notes) => _notes.AddRange(notes);
    }
}
