using System;
using System.Collections.Generic;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// <c>people.json</c>: the world size of a sprite, the looks, and which look each unit definition uses. Every look a
    /// binding names exists; ids are unique.
    /// </summary>
    public sealed class PeopleAppearance
    {
        private readonly PersonLookDefinition[] _looks;
        private readonly UnitLookBinding[] _units;
        private readonly PoseClipDefinition[] _poseClips;

        /// <summary>The people manifest.</summary>
        /// <exception cref="ArgumentException">
        /// Negative height, a look twice, a unit twice, a binding to a missing look or a pose listed twice in
        /// <paramref name="poseClips"/> (null = <see cref="PoseClipDefinition.Defaults"/>).
        /// </exception>
        public PeopleAppearance(int cellWorldHeightMilli, IReadOnlyList<PersonLookDefinition> looks,
            IReadOnlyList<UnitLookBinding> units, IReadOnlyList<PoseClipDefinition> poseClips = null)
        {
            if (cellWorldHeightMilli < 0)
            {
                throw new ArgumentException("cellWorldHeightMilli must be 0 or more, got " + cellWorldHeightMilli);
            }

            if (looks == null)
            {
                throw new ArgumentNullException(nameof(looks));
            }

            if (units == null)
            {
                throw new ArgumentNullException(nameof(units));
            }

            CellWorldHeightMilli = cellWorldHeightMilli;
            _looks = new PersonLookDefinition[looks.Count];
            var lookIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < looks.Count; i++)
            {
                _looks[i] = looks[i] ?? throw new ArgumentException("look " + i + " is null");
                if (!lookIds.Add(looks[i].Id))
                {
                    throw new ArgumentException("look \"" + looks[i].Id + "\" is listed twice");
                }
            }

            _units = new UnitLookBinding[units.Count];
            var unitIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < units.Count; i++)
            {
                UnitLookBinding binding = units[i];
                if (binding.UnitId == null)
                {
                    throw new ArgumentException("unit binding " + i + " is empty");
                }

                if (!unitIds.Add(binding.UnitId))
                {
                    throw new ArgumentException("unit \"" + binding.UnitId + "\" is bound twice");
                }

                if (!lookIds.Contains(binding.LookId))
                {
                    throw new ArgumentException("unit \"" + binding.UnitId + "\" uses look \"" + binding.LookId + "\", which is not listed");
                }

                _units[i] = binding;
            }

            IReadOnlyList<PoseClipDefinition> table = poseClips ?? PoseClipDefinition.Defaults;
            _poseClips = new PoseClipDefinition[table.Count];
            var poses = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < table.Count; i++)
            {
                _poseClips[i] = table[i] ?? throw new ArgumentException("pose clip " + i + " is null");
                if (!poses.Add(table[i].Pose))
                {
                    throw new ArgumentException("pose \"" + table[i].Pose + "\" is listed twice");
                }
            }
        }

        /// <summary>Which clip each pose shows (plan F8.7), in file order.</summary>
        public IReadOnlyList<PoseClipDefinition> PoseClips => _poseClips;

        /// <summary>World height of 96 sprite pixels, in 1/1000 Unity units; 0 = not calibrated (presentation default).</summary>
        public int CellWorldHeightMilli { get; }

        /// <summary>In file order.</summary>
        public IReadOnlyList<PersonLookDefinition> Looks => _looks;

        /// <summary>In file order.</summary>
        public IReadOnlyList<UnitLookBinding> Units => _units;

        /// <summary>A look by id, or null.</summary>
        public PersonLookDefinition FindLook(string id)
        {
            for (int i = 0; i < _looks.Length; i++)
            {
                if (_looks[i].Id == id)
                {
                    return _looks[i];
                }
            }

            return null;
        }
    }
}
