using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.AI
{
    /// <summary>
    /// Reads and writes <see cref="AiSkillCatalog"/> (<c>populous.ai.skill</c> v1, FourCC <c>PAIS</c>): <c>curves[]</c> of
    /// <c>{ id, kind: value|scale, points[] { skill, value }, doc? }</c> (anchors ascending from skill 0 to 255) and
    /// <c>presets[]</c> of <c>{ id, skill }</c> and the optional <c>expert { fromSkill, set[] { id, value } }</c>. Curve and
    /// expert ids are checked against the parameter catalog when the AI starts.
    /// </summary>
    public static class AiSkillCatalogSerializer
    {
        /// <summary>Format version.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ai.skill";

        /// <summary>Most anchors one curve may hold.</summary>
        public const int MaxPoints = 16;

        /// <summary>Binary container kind.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PAIS");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "curves", "presets", "expert" };
        private static readonly string[] ExpertKeys = { "fromSkill", "set" };
        private static readonly string[] SettingKeys = { "id", "value" };

        /// <summary>Most settings the expert profile may hold.</summary>
        public const int MaxExpertSettings = 64;
        private static readonly string[] CurveKeys = { "id", "kind", "points", "doc" };
        private static readonly string[] PointKeys = { "skill", "value" };
        private static readonly string[] PresetKeys = { "id", "skill" };
        private static readonly string[] KindNames = { "value", "scale" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(AiSkillCatalog value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var curves = new BJArray(value.CurveCount);
            for (int i = 0; i < value.CurveCount; i++)
            {
                AiSkillCurve curve = value.CurveAt(i);
                var dom = new BJObject();
                dom.Add("id", curve.Id);
                dom.Add("kind", KindNames[(int)curve.Kind]);
                var points = new BJArray(curve.PointCount);
                for (int p = 0; p < curve.PointCount; p++)
                {
                    var point = new BJObject();
                    point.Add("skill", curve.PointAt(p).Skill);
                    point.Add("value", curve.PointAt(p).Value);
                    points.Add(point);
                }

                dom.Add("points", points);
                if (curve.Doc.Length > 0)
                {
                    dom.Add("doc", curve.Doc);
                }

                curves.Add(dom);
            }

            root.Add("curves", curves);
            if (value.ExpertSkill != AiSkillCatalog.NoExpert)
            {
                var expert = new BJObject();
                expert.Add("fromSkill", value.ExpertSkill);
                var set = new BJArray(value.ExpertCount);
                for (int i = 0; i < value.ExpertCount; i++)
                {
                    var setting = new BJObject();
                    setting.Add("id", value.ExpertAt(i).Id);
                    setting.Add("value", value.ExpertAt(i).Value);
                    set.Add(setting);
                }

                expert.Add("set", set);
                root.Add("expert", expert);
            }

            var presets = new BJArray(value.PresetCount);
            for (int i = 0; i < value.PresetCount; i++)
            {
                var dom = new BJObject();
                dom.Add("id", value.PresetAt(i).Id);
                dom.Add("skill", value.PresetAt(i).Skill);
                presets.Add(dom);
            }

            root.Add("presets", presets);
            return root;
        }

        /// <summary>Reads a catalog from its DOM.</summary>
        /// <exception cref="ContentFormatException">Malformed content.</exception>
        public static AiSkillCatalog FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "curves", string.Empty);
            var curves = new List<AiSkillCurve>(array.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("curves", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, CurveKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!seen.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate curve \"" + id + "\"");
                }

                string kindPath = DomFields.Path(path, "kind");
                int kind = Array.IndexOf(KindNames, DomFields.RequiredString(dom, "kind", path));
                if (kind < 0)
                {
                    throw new ContentFormatException(kindPath, "expected " + string.Join(", ", KindNames));
                }

                curves.Add(new AiSkillCurve(id, (AiSkillCurveKind)kind, ReadPoints(dom, path, trust), DomFields.OptionalString(dom, "doc", path, null)));
            }

            BJArray presetArray = DomFields.OptionalArray(root, "presets", string.Empty);
            var presets = new List<AiSkillPreset>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; presetArray != null && i < presetArray.Count; i++)
            {
                string path = DomFields.Index("presets", i);
                BJObject dom = DomFields.AsObject(presetArray[i], path);
                DomFields.CheckKeys(dom, path, trust, PresetKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!names.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate preset \"" + id + "\"");
                }

                presets.Add(new AiSkillPreset(id, DomFields.RequiredInt(dom, "skill", path, 0, 255)));
            }

            int expertSkill = AiSkillCatalog.NoExpert;
            var expertSettings = new List<AiOpeningSetting>();
            BJObject expertDom = DomFields.OptionalObject(root, "expert", string.Empty);
            if (expertDom != null)
            {
                DomFields.CheckKeys(expertDom, "expert", trust, ExpertKeys);
                expertSkill = DomFields.RequiredInt(expertDom, "fromSkill", "expert", 0, 255);
                BJArray set = DomFields.RequiredArray(expertDom, "set", "expert");
                if (set.Count > MaxExpertSettings)
                {
                    throw new ContentFormatException("expert.set", "at most " + MaxExpertSettings + " settings");
                }

                var ids = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < set.Count; i++)
                {
                    string path = DomFields.Index("expert.set", i);
                    BJObject dom = DomFields.AsObject(set[i], path);
                    DomFields.CheckKeys(dom, path, trust, SettingKeys);
                    string id = DomFields.RequiredString(dom, "id", path);
                    if (!ids.Add(id))
                    {
                        throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate setting \"" + id + "\"");
                    }

                    expertSettings.Add(new AiOpeningSetting(id, DomFields.RequiredInt(dom, "value", path)));
                }
            }

            return new AiSkillCatalog(curves, presets, expertSkill, expertSettings);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(AiSkillCatalog value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static AiSkillCatalog FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked container.</summary>
        public static byte[] ToBinary(AiSkillCatalog value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked container.</summary>
        public static AiSkillCatalog FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        // Anchors: 2 to MaxPoints, skills strictly ascending, the first at 0 and the last at 255.
        private static List<AiSkillPoint> ReadPoints(BJObject dom, string path, ContentTrust trust)
        {
            string pointsPath = DomFields.Path(path, "points");
            BJArray array = DomFields.RequiredArray(dom, "points", path);
            if (array.Count < 2 || array.Count > MaxPoints)
            {
                throw new ContentFormatException(pointsPath, "a curve needs 2 to " + MaxPoints + " anchors");
            }

            var points = new List<AiSkillPoint>(array.Count);
            for (int p = 0; p < array.Count; p++)
            {
                string pointPath = DomFields.Index(pointsPath, p);
                BJObject point = DomFields.AsObject(array[p], pointPath);
                DomFields.CheckKeys(point, pointPath, trust, PointKeys);
                int skill = DomFields.RequiredInt(point, "skill", pointPath, 0, 255);
                if (p > 0 && skill <= points[p - 1].Skill)
                {
                    throw new ContentFormatException(DomFields.Path(pointPath, "skill"), "anchors must be in ascending skill");
                }

                points.Add(new AiSkillPoint(skill, DomFields.RequiredInt(point, "value", pointPath)));
            }

            if (points[0].Skill != 0 || points[points.Count - 1].Skill != 255)
            {
                throw new ContentFormatException(pointsPath, "anchors must start at skill 0 and end at 255");
            }

            return points;
        }
    }
}
