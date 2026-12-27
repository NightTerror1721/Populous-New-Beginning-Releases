using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.AI
{
    /// <summary>
    /// <see cref="AiParameterCatalog"/> ⇄ BinJson2 DOM ⇄ JSON (<c>Content/AI/parameters.json</c>) or the baked <c>.bjson</c>.
    /// Format <c>populous.ai.parameters</c> (kind "PAIP"), version 1 (plan F15.2).
    /// </summary>
    public static class AiParameterCatalogSerializer
    {
        /// <summary>Version written by this build.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ai.parameters";

        /// <summary>FourCC of the baked file.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PAIP");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "parameters" };

        private static readonly string[] ParameterKeys = { "id", "type", "default", "min", "max", "doc" };

        private static readonly string[] TypeNames = { "integer", "bool", "percent", "ticks", "turns", "cells" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(AiParameterCatalog value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var parameters = new BJArray(value.Count);
            for (int i = 0; i < value.Count; i++)
            {
                AiParameterDefinition p = value[i];
                var dom = new BJObject();
                dom.Add("id", p.Id);
                dom.Add("type", TypeNames[(int)p.Type]);
                dom.Add("default", p.Default);
                if (p.Type != AiParameterType.Bool)
                {
                    dom.Add("min", p.Min);
                    dom.Add("max", p.Max);
                }

                if (p.Doc.Length > 0)
                {
                    dom.Add("doc", p.Doc);
                }

                parameters.Add(dom);
            }

            root.Add("parameters", parameters);
            return root;
        }

        /// <summary>Reads the catalog.</summary>
        /// <exception cref="ContentFormatException">A field is missing or wrong.</exception>
        public static AiParameterCatalog FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            BJArray array = DomFields.RequiredArray(root, "parameters", string.Empty);
            var list = new List<AiParameterDefinition>(array.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < array.Count; i++)
            {
                string path = DomFields.Index("parameters", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, ParameterKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!seen.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate parameter \"" + id + "\"");
                }

                string typeName = DomFields.RequiredString(dom, "type", path);
                int type = Array.IndexOf(TypeNames, typeName);
                if (type < 0)
                {
                    throw new ContentFormatException(DomFields.Path(path, "type"), "expected " + string.Join(", ", TypeNames));
                }

                bool isBool = type == (int)AiParameterType.Bool;
                int min = DomFields.OptionalInt(dom, "min", path, isBool ? 0 : int.MinValue);
                int max = DomFields.OptionalInt(dom, "max", path, isBool ? 1 : int.MaxValue);
                int value = DomFields.RequiredInt(dom, "default", path);
                if (min > max || value < min || value > max)
                {
                    throw new ContentFormatException(DomFields.Path(path, "default"), "must lie in [" + min + ", " + max + "]");
                }

                list.Add(new AiParameterDefinition(id, (AiParameterType)type, value, min, max, DomFields.OptionalString(dom, "doc", path, null)));
            }

            return new AiParameterCatalog(list);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(AiParameterCatalog value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static AiParameterCatalog FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked file.</summary>
        public static byte[] ToBinary(AiParameterCatalog value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked file.</summary>
        public static AiParameterCatalog FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);
    }
}
