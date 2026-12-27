using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>
    /// The AI difficulty data (plan F15.11a, <c>Content/AI/difficulty.json</c>): one curve per skill-driven parameter, the
    /// named presets and the expert profile (parameter values a tribe gets from <see cref="ExpertSkill"/> up, on the skill
    /// layer, over its character: found by self-play search against skill 192). A tribe's skill 0-255 is independent of its
    /// character.
    /// </summary>
    public sealed class AiSkillCatalog
    {
        /// <summary>No curves and no presets: the skill changes nothing.</summary>
        public static readonly AiSkillCatalog Empty = new AiSkillCatalog(Array.Empty<AiSkillCurve>(), Array.Empty<AiSkillPreset>());

        /// <summary>The skill every tribe has unless set ("normal"; parameters without a curve keep their default there).</summary>
        public const int DefaultSkill = 128;

        private readonly AiSkillCurve[] _curves;
        private readonly AiSkillPreset[] _presets;
        private readonly AiOpeningSetting[] _expert;

        /// <summary>No expert profile: <see cref="ExpertSkill"/> is out of reach.</summary>
        public const int NoExpert = 256;

        /// <summary>A catalog without an expert profile.</summary>
        public AiSkillCatalog(IReadOnlyList<AiSkillCurve> curves, IReadOnlyList<AiSkillPreset> presets)
            : this(curves, presets, NoExpert, Array.Empty<AiOpeningSetting>())
        {
        }

        /// <summary>A catalog whose expert profile <paramref name="expert"/> applies from skill <paramref name="expertSkill"/> (0-255, or <see cref="NoExpert"/>).</summary>
        public AiSkillCatalog(IReadOnlyList<AiSkillCurve> curves, IReadOnlyList<AiSkillPreset> presets, int expertSkill,
            IReadOnlyList<AiOpeningSetting> expert)
        {
            if (expert == null)
            {
                throw new ArgumentNullException(nameof(expert));
            }

            if (expertSkill < 0 || expertSkill > NoExpert)
            {
                throw new ArgumentOutOfRangeException(nameof(expertSkill));
            }

            ExpertSkill = expertSkill;
            _expert = new AiOpeningSetting[expert.Count];
            for (int i = 0; i < expert.Count; i++)
            {
                _expert[i] = expert[i];
            }

            if (curves == null)
            {
                throw new ArgumentNullException(nameof(curves));
            }

            if (presets == null)
            {
                throw new ArgumentNullException(nameof(presets));
            }

            _curves = new AiSkillCurve[curves.Count];
            for (int i = 0; i < curves.Count; i++)
            {
                _curves[i] = curves[i] ?? throw new ArgumentException("null curve", nameof(curves));
            }

            _presets = new AiSkillPreset[presets.Count];
            for (int i = 0; i < presets.Count; i++)
            {
                _presets[i] = presets[i];
            }
        }

        /// <summary>Number of curves.</summary>
        public int CurveCount => _curves.Length;

        /// <summary>Curve <paramref name="index"/>.</summary>
        public AiSkillCurve CurveAt(int index) => _curves[index];

        /// <summary>Number of presets.</summary>
        public int PresetCount => _presets.Length;

        /// <summary>Lowest skill that gets the expert profile (<see cref="NoExpert"/> = none).</summary>
        public int ExpertSkill { get; }

        /// <summary>Number of expert settings.</summary>
        public int ExpertCount => _expert.Length;

        /// <summary>Expert setting <paramref name="index"/>: a parameter value on the skill layer (it replaces that parameter's curve).</summary>
        public AiOpeningSetting ExpertAt(int index) => _expert[index];

        /// <summary>Preset <paramref name="index"/>.</summary>
        public AiSkillPreset PresetAt(int index) => _presets[index];

        /// <summary>The skill named <paramref name="id"/> (ordinal); false when there is no such preset.</summary>
        public bool TryPreset(string id, out int skill)
        {
            for (int i = 0; i < _presets.Length; i++)
            {
                if (string.Equals(_presets[i].Id, id, StringComparison.Ordinal))
                {
                    skill = _presets[i].Skill;
                    return true;
                }
            }

            skill = DefaultSkill;
            return false;
        }
    }
}
