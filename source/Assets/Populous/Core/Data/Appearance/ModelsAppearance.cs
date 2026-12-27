using System;
using System.Collections.Generic;

namespace Populous.Data.Appearance
{
    /// <summary>
    /// <c>models.json</c>: what exists (models, per-world atlases) and who uses it (model sets of bindings). A model no set
    /// binds is imported but unclassified. Every model a binding names exists; ids are unique; the first set is the
    /// default of levels that name none.
    /// </summary>
    public sealed class ModelsAppearance
    {
        private readonly ModelDefinition[] _models;
        private readonly ModelSetDefinition[] _sets;
        private readonly WorldModelAtlas[] _atlases;
        private readonly Dictionary<string, ModelDefinition> _modelById;

        /// <summary>The models manifest.</summary>
        /// <exception cref="ArgumentException">A null entry, an id twice, or a binding to a missing model.</exception>
        public ModelsAppearance(IReadOnlyList<ModelDefinition> models, IReadOnlyList<ModelSetDefinition> sets,
            IReadOnlyList<WorldModelAtlas> atlases)
            : this(models, sets, atlases, 0)
        {
        }

        /// <summary>
        /// The models manifest with the animated flame of the atlases: <paramref name="flameFrames"/> frames (0 = none), one
        /// per game turn, laid out in every atlas from row 512 of the right half, 8 a row, frame 0 where the flame faces'
        /// uv point.
        /// </summary>
        /// <exception cref="ArgumentException">A null entry, an id twice, a binding to a missing model, or a negative frame count.</exception>
        public ModelsAppearance(IReadOnlyList<ModelDefinition> models, IReadOnlyList<ModelSetDefinition> sets,
            IReadOnlyList<WorldModelAtlas> atlases, int flameFrames)
        {
            if (flameFrames < 0 || flameFrames > MaxFlameFrames)
            {
                throw new ArgumentException("flame frames must be 0 … " + MaxFlameFrames + ", got " + flameFrames);
            }

            FlameFrames = flameFrames;
            if (models == null || sets == null || atlases == null)
            {
                throw new ArgumentNullException(models == null ? nameof(models) : sets == null ? nameof(sets) : nameof(atlases));
            }

            _models = new ModelDefinition[models.Count];
            _modelById = new Dictionary<string, ModelDefinition>(models.Count, StringComparer.Ordinal);
            for (int i = 0; i < models.Count; i++)
            {
                ModelDefinition model = models[i] ?? throw new ArgumentException("model " + i + " is null");
                if (_modelById.ContainsKey(model.Id))
                {
                    throw new ArgumentException("model \"" + model.Id + "\" is listed twice");
                }

                _modelById[model.Id] = model;
                _models[i] = model;
            }

            _sets = new ModelSetDefinition[sets.Count];
            var setIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < sets.Count; i++)
            {
                ModelSetDefinition set = sets[i] ?? throw new ArgumentException("model set " + i + " is null");
                if (!setIds.Add(set.Id))
                {
                    throw new ArgumentException("model set \"" + set.Id + "\" is listed twice");
                }

                foreach (ModelBinding binding in set.Bindings)
                {
                    for (int c = 0; c < binding.ChoiceCount; c++)
                    {
                        foreach (string model in binding.Choice(c))
                        {
                            if (!_modelById.ContainsKey(model))
                            {
                                throw new ArgumentException("set " + set.Id + ": " + binding.DefinitionId + " uses model \"" + model + "\", which is not listed");
                            }
                        }
                    }
                }

                _sets[i] = set;
            }

            _atlases = new WorldModelAtlas[atlases.Count];
            var worlds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < atlases.Count; i++)
            {
                WorldModelAtlas atlas = atlases[i] ?? throw new ArgumentException("atlas " + i + " is null");
                if (!worlds.Add(atlas.WorldId))
                {
                    throw new ArgumentException("world \"" + atlas.WorldId + "\" has two model atlases");
                }

                _atlases[i] = atlas;
            }
        }

        /// <summary>Most flame frames an atlas holds (8 a row from row 512 down to the highlight tiles at row 768).</summary>
        public const int MaxFlameFrames = 64;

        /// <summary>Frames of the animated flame in the atlases (0 = none); one per game turn.</summary>
        public int FlameFrames { get; }

        /// <summary>In file order.</summary>
        public IReadOnlyList<ModelDefinition> Models => _models;

        /// <summary>In file order; the first is the default.</summary>
        public IReadOnlyList<ModelSetDefinition> Sets => _sets;

        /// <summary>In file order.</summary>
        public IReadOnlyList<WorldModelAtlas> Atlases => _atlases;

        /// <summary>A model by id, or null.</summary>
        public ModelDefinition FindModel(string id) => id != null && _modelById.TryGetValue(id, out ModelDefinition model) ? model : null;

        /// <summary>A set by id; the default set when <paramref name="id"/> is null or empty; null when unknown.</summary>
        public ModelSetDefinition FindSet(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return _sets.Length > 0 ? _sets[0] : null;
            }

            for (int i = 0; i < _sets.Length; i++)
            {
                if (_sets[i].Id == id)
                {
                    return _sets[i];
                }
            }

            return null;
        }

        /// <summary>The atlas of a world, or null.</summary>
        public WorldModelAtlas FindAtlas(string worldId)
        {
            for (int i = 0; i < _atlases.Length; i++)
            {
                if (_atlases[i].WorldId == worldId)
                {
                    return _atlases[i];
                }
            }

            return null;
        }
    }
}
