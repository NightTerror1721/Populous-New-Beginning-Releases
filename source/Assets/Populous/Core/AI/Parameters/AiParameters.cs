using System;
using Populous.Core.Hashing;
using Populous.Core.Serialization;
using Populous.Data.AI;

namespace Populous.AI.Parameters
{
    /// <summary>
    /// The parameter values of one tribe's AI, by layer (<see cref="AiParameterLayer"/>). Values are clamped to each
    /// parameter's range when set; <see cref="Get"/> is an array read (the resolved value is kept up to date on every set).
    /// Parameters are addressed by index (<see cref="AiParameterCatalog.Require"/> once, never by id per tick).
    /// Every layer holds values as authored; a <see cref="AiParameterType.Ticks"/> value is authored at 48 ticks per
    /// second and <see cref="Get"/> returns it at the match rate (<see cref="AiClock"/>), <see cref="GetAuthored"/> as authored.
    /// </summary>
    public sealed class AiParameters : IStateHashable
    {
        private const int LayerCount = 6;

        private readonly int[] _values;
        private readonly bool[] _set;
        private readonly int[] _resolved;
        private readonly bool[] _scale;
        private readonly bool[] _ticks;
        private readonly AiClock _clock;

        /// <summary>Creates the values of one tribe at their defaults, for a match at 48 ticks per second.</summary>
        public AiParameters(AiParameterCatalog catalog)
            : this(catalog, AiClock.Reference)
        {
        }

        /// <summary>Creates the values of one tribe at their defaults; tick values are converted with <paramref name="clock"/>.</summary>
        public AiParameters(AiParameterCatalog catalog, AiClock clock)
        {
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _clock = clock;
            int count = catalog.Count;
            _ticks = new bool[count];
            _values = new int[count * LayerCount];
            _set = new bool[count * LayerCount];
            _resolved = new int[count];
            _scale = new bool[count];
            for (int i = 0; i < count; i++)
            {
                _values[i * LayerCount] = catalog[i].Default;
                _set[i * LayerCount] = true;
                _ticks[i] = catalog[i].Type == AiParameterType.Ticks && !clock.IsReference; // not saved, fixed at build
                _resolved[i] = InMatch(i, catalog[i].Default);
            }
        }

        /// <summary>What the parameters are.</summary>
        public AiParameterCatalog Catalog { get; }

        /// <summary>The value in force (a <see cref="AiParameterType.Ticks"/> value at the match rate).</summary>
        public int Get(int index) => _resolved[index];

        /// <summary>The value in force as authored (a <see cref="AiParameterType.Ticks"/> value in ticks at 48 per second).</summary>
        public int GetAuthored(int index) => ValueOf(index, SourceOf(index));

        /// <summary>
        /// <see cref="Set"/> with a value at the match rate (what <see cref="Get"/> returns; scripts and the inspector give
        /// ticks of the match): a <see cref="AiParameterType.Ticks"/> value is stored as authored. Returns the value in force.
        /// </summary>
        public int SetInMatch(int index, AiParameterLayer layer, int value)
        {
            Set(index, layer, _ticks[index] ? _clock.ToReference(value) : value);
            return _resolved[index];
        }

        /// <summary>True when <paramref name="layer"/> sets parameter <paramref name="index"/>.</summary>
        public bool IsSet(int index, AiParameterLayer layer) => _set[(index * LayerCount) + (int)layer];

        /// <summary>The value of one layer (meaningful only when <see cref="IsSet"/>).</summary>
        public int GetLayer(int index, AiParameterLayer layer) => _values[(index * LayerCount) + (int)layer];

        /// <summary>The highest layer that sets parameter <paramref name="index"/>.</summary>
        public AiParameterLayer SourceOf(int index)
        {
            int baseSlot = index * LayerCount;
            for (int layer = LayerCount - 1; layer > 0; layer--)
            {
                if (_set[baseSlot + layer])
                {
                    return (AiParameterLayer)layer;
                }
            }

            return AiParameterLayer.Default;
        }

        /// <summary>Sets parameter <paramref name="index"/> on <paramref name="layer"/>, clamped; returns the stored value.</summary>
        public int Set(int index, AiParameterLayer layer, int value)
        {
            int clamped = Catalog[index].Clamp(value);
            int slot = (index * LayerCount) + (int)layer;
            _values[slot] = clamped;
            _set[slot] = true;
            if (layer == AiParameterLayer.Skill)
            {
                _scale[index] = false;
            }

            Resolve(index);
            return clamped;
        }

        /// <summary>
        /// Sets a Scale skill curve's value (plan F15.11a): the skill layer of parameter <paramref name="index"/> becomes the
        /// value below it (character, else default) × <paramref name="percent"/> / 100, rounded and clamped.
        /// </summary>
        public void SetScale(int index, int percent)
        {
            int slot = (index * LayerCount) + (int)AiParameterLayer.Skill;
            _values[slot] = Math.Max(0, percent);
            _set[slot] = true;
            _scale[index] = true;
            Resolve(index);
        }

        /// <summary>True when the skill layer of parameter <paramref name="index"/> is a scale (percent), not a value.</summary>
        public bool IsScale(int index) => _scale[index];

        /// <summary>Removes the value of <paramref name="layer"/> (the default layer cannot be removed).</summary>
        public void Reset(int index, AiParameterLayer layer)
        {
            if (layer == AiParameterLayer.Default)
            {
                return;
            }

            int slot = (index * LayerCount) + (int)layer;
            _set[slot] = false;
            _values[slot] = 0;
            if (layer == AiParameterLayer.Skill)
            {
                _scale[index] = false;
            }

            Resolve(index);
        }

        /// <summary>Goes back one layer: removes the highest layer that sets the parameter (Lua <c>reset()</c>).</summary>
        public void ResetTop(int index) => Reset(index, SourceOf(index));

        /// <summary>Removes every value of <paramref name="layer"/> (for example a new character replaces the old one).</summary>
        public void ClearLayer(AiParameterLayer layer)
        {
            for (int i = 0; i < _resolved.Length; i++)
            {
                Reset(i, layer);
            }
        }

        /// <inheritdoc />
        public void AppendTo(ref StateHasher hasher)
        {
            hasher.Add(_resolved.Length);
            for (int i = 0; i < _values.Length; i++)
            {
                if (_set[i])
                {
                    hasher.Add(i);
                    hasher.Add(_values[i]);
                }
            }

            for (int i = 0; i < _scale.Length; i++)
            {
                if (_scale[i])
                {
                    hasher.Add(i);
                }
            }
        }

        // A Character value set under a Scale skill layer is rescaled at once: the scale always reads the layers below.
        /// <summary>
        /// The value parameter <paramref name="index"/> would have without <paramref name="layer"/> and the layers above it
        /// (a tactic builds on the layers below its own).
        /// </summary>
        public int GetBelow(int index, AiParameterLayer layer)
        {
            int baseSlot = index * LayerCount;
            for (int below = (int)layer - 1; below > 0; below--)
            {
                if (_set[baseSlot + below])
                {
                    return ValueOf(index, (AiParameterLayer)below);
                }
            }

            return _values[baseSlot];
        }

        private void Resolve(int index) => _resolved[index] = InMatch(index, ValueOf(index, SourceOf(index)));

        private int InMatch(int index, int value) => _ticks[index] ? _clock.Ticks(value) : value;

        // The value of `source` (a Scale skill curve applied to the layers below it).
        private int ValueOf(int index, AiParameterLayer source)
        {
            int value = _values[(index * LayerCount) + (int)source];
            if (source == AiParameterLayer.Skill && _scale[index])
            {
                int below = _values[index * LayerCount];
                if (_set[(index * LayerCount) + (int)AiParameterLayer.Character])
                {
                    below = _values[(index * LayerCount) + (int)AiParameterLayer.Character];
                }

                long product = (long)below * value * 2;
                long scaled = (product + 100) / 200; // rounded half away from zero
                if (product < 0)
                {
                    scaled = -((100 - product) / 200);
                }

                value = Catalog[index].Clamp((int)Math.Max(int.MinValue, Math.Min(int.MaxValue, scaled)));
            }

            return value;
        }

        /// <summary>
        /// Writes the state (plan F17.3; every field that changes during a match, by hand): each parameter by its id, so a save
        /// outlives parameters added, removed or reordered in the content.
        /// </summary>
        internal void WriteState(StateWriter writer)
        {
            writer.Add(LayerCount);
            writer.Add(Catalog.Count);
            for (int i = 0; i < Catalog.Count; i++)
            {
                writer.Add(Catalog[i].Id);
                for (int layer = 0; layer < LayerCount; layer++)
                {
                    writer.Add(_values[(i * LayerCount) + layer]);
                    writer.Add(_set[(i * LayerCount) + layer]);
                }

                writer.Add(_resolved[i]);
                writer.Add(_scale[i]);
            }
        }

        /// <summary>Overwrites the state with what <see cref="WriteState"/> wrote (the current layout).</summary>
        internal void ReadState(StateReader reader) => ReadState(reader, TribeAi.SaveVersion);

        /// <summary>
        /// Overwrites the state with what <see cref="WriteState"/> wrote in AI layout <paramref name="version"/>. A parameter
        /// the save has and the content no longer has is skipped; one the content added keeps its value of this match's
        /// setup. Before layout 5 the parameters were saved by position: skipped, the values of this match's setup stay.
        /// </summary>
        internal void ReadState(StateReader reader, ushort version)
        {
            if (version < TribeAi.ParametersByIdVersion)
            {
                // Saved by position: which value is which parameter is unknown once the catalog changed, so the values of
                // this match's setup (same character and skill) stay; only a script's change since the start is lost.
                int[] values = null;
                bool[] flags = null;
                reader.ReadArray(ref values, 1 << 24);
                reader.ReadArray(ref flags, 1 << 24);
                reader.ReadArray(ref values, 1 << 24);
                reader.ReadArray(ref flags, 1 << 24);
                return;
            }

            int layers = reader.ReadInt();
            if (layers < 1 || layers > 64)
            {
                throw new StateFormatException("AI parameters with " + layers + " layers");
            }

            int count = reader.ReadCount(1 << 16);
            for (int i = 0; i < count; i++)
            {
                int index = Catalog.IndexOf(reader.ReadString(256));
                for (int layer = 0; layer < layers; layer++)
                {
                    int value = reader.ReadInt();
                    bool isSet = reader.ReadBool();
                    if (index >= 0 && layer < LayerCount)
                    {
                        _values[(index * LayerCount) + layer] = value;
                        _set[(index * LayerCount) + layer] = isSet;
                    }
                }

                int resolvedValue = reader.ReadInt();
                bool scaled = reader.ReadBool();
                if (index >= 0)
                {
                    _resolved[index] = resolvedValue;
                    _scale[index] = scaled;
                }
            }
        }
    }
}
