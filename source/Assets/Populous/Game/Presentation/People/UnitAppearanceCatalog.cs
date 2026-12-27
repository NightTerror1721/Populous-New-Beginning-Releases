using System;
using System.Collections.Generic;
using Populous.Core.Diagnostics;

namespace Populous.Presentation.People
{
    /// <summary>Unit definition id → look. An id with no look gets the placeholder look, logged once per id.</summary>
    public sealed class UnitAppearanceCatalog
    {
        private const string Category = "appearance";

        private readonly Dictionary<string, PersonLook> _lookByUnit;
        private readonly Dictionary<string, PersonLook> _lookById;
        private readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);
        private readonly ILog _log;

        /// <summary>A catalog.</summary>
        public UnitAppearanceCatalog(float cellWorldHeight, Dictionary<string, PersonLook> lookById,
            Dictionary<string, PersonLook> lookByUnit, PersonLook placeholder, ILog log)
        {
            if (!(cellWorldHeight > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(cellWorldHeight), cellWorldHeight, "must be positive");
            }

            CellWorldHeight = cellWorldHeight;
            _lookById = lookById ?? throw new ArgumentNullException(nameof(lookById));
            _lookByUnit = lookByUnit ?? throw new ArgumentNullException(nameof(lookByUnit));
            Placeholder = placeholder ?? throw new ArgumentNullException(nameof(placeholder));
            _log = log;
        }

        private readonly Dictionary<UnityEngine.Texture, UnityEngine.Texture> _masks = new Dictionary<UnityEngine.Texture, UnityEngine.Texture>();

        /// <summary>The shade mask of a sheet (plan F19.4.3), or null when it has none (nothing is recoloured).</summary>
        public UnityEngine.Texture MaskOf(UnityEngine.Texture sheet) =>
            sheet != null && _masks.TryGetValue(sheet, out UnityEngine.Texture mask) ? mask : null;

        /// <summary>Records a sheet's shade mask (the loader).</summary>
        public void SetMask(UnityEngine.Texture sheet, UnityEngine.Texture mask)
        {
            if (sheet != null && mask != null)
            {
                _masks[sheet] = mask;
            }
        }

        /// <summary>Which clip each pose shows (plan F8.7; set by the loader from <c>people.json</c>).</summary>
        public PoseClipTable PoseClips { get; set; } = PoseClipTable.Default;

        /// <summary>World height of a 96-pixel cell.</summary>
        public float CellWorldHeight { get; }

        /// <summary>The look shown for units with no look.</summary>
        public PersonLook Placeholder { get; }

        /// <summary>Looks in the catalog.</summary>
        public int LookCount => _lookById.Count;

        /// <summary>The look of a unit definition; false (and the placeholder) when it has none.</summary>
        public bool TryGetLook(string unitDefinitionId, out PersonLook look)
        {
            if (unitDefinitionId != null && _lookByUnit.TryGetValue(unitDefinitionId, out look))
            {
                return true;
            }

            if (_reported.Add(unitDefinitionId ?? string.Empty) && _log != null && _log.IsEnabled(LogLevel.Warning))
            {
                _log.Write(LogLevel.Warning, Category, "unit \"" + unitDefinitionId + "\" has no look; showing the placeholder");
            }

            look = Placeholder;
            return false;
        }

        /// <summary>A look by its own id (for tools and tests).</summary>
        public bool TryGetLookById(string lookId, out PersonLook look) => _lookById.TryGetValue(lookId ?? string.Empty, out look);
    }
}
