using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>
    /// A difficulty curve over the skill level 0-255 for one AI parameter (plan F15.11a, catalogue <c>skill</c>): anchors in
    /// ascending skill from 0 to 255 (checked here), linear between them (<see cref="Evaluate"/>, integer, rounded half away from zero).
    /// </summary>
    public sealed class AiSkillCurve
    {
        private readonly AiSkillPoint[] _points;

        /// <summary>A curve; anchors are checked by the serializer.</summary>
        public AiSkillCurve(string id, AiSkillCurveKind kind, IReadOnlyList<AiSkillPoint> points, string doc = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Kind = kind;
            if (points == null || points.Count < 2)
            {
                throw new ArgumentException("a curve needs at least two anchors", nameof(points));
            }

            _points = new AiSkillPoint[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                _points[i] = points[i];
                if (i > 0 && points[i].Skill <= points[i - 1].Skill)
                {
                    throw new ArgumentException("anchors must be in ascending skill", nameof(points));
                }
            }

            if (_points[0].Skill != 0 || _points[_points.Length - 1].Skill != 255)
            {
                throw new ArgumentException("anchors must start at skill 0 and end at 255", nameof(points));
            }

            Doc = doc ?? string.Empty;
        }

        /// <summary>The parameter id the curve sets.</summary>
        public string Id { get; }

        /// <summary>Value or Scale.</summary>
        public AiSkillCurveKind Kind { get; }

        /// <summary>A short description (data only).</summary>
        public string Doc { get; }

        /// <summary>Number of anchors.</summary>
        public int PointCount => _points.Length;

        /// <summary>Anchor <paramref name="index"/>.</summary>
        public AiSkillPoint PointAt(int index) => _points[index];

        /// <summary>The curve at <paramref name="skill"/> (clamped to 0-255): exact at anchors, linear between them.</summary>
        public int Evaluate(int skill)
        {
            skill = Math.Max(0, Math.Min(255, skill));
            for (int i = 1; i < _points.Length; i++)
            {
                AiSkillPoint high = _points[i];
                if (skill > high.Skill)
                {
                    continue;
                }

                AiSkillPoint low = _points[i - 1];
                int span = high.Skill - low.Skill;
                if (span <= 0)
                {
                    return high.Value;
                }

                long scaled = (long)(high.Value - low.Value) * (skill - low.Skill) * 2;
                long rounded;
                if (scaled >= 0)
                {
                    rounded = (scaled + span) / (2 * span);
                }
                else
                {
                    rounded = -((span - scaled) / (2 * span));
                }

                return low.Value + (int)rounded;
            }

            return _points[_points.Length - 1].Value;
        }
    }
}
