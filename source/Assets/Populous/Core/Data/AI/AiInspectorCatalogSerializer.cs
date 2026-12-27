using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.AI
{
    /// <summary>
    /// Reads and writes <see cref="AiInspectorCatalog"/> (<c>populous.ai.inspector</c> v1, FourCC <c>PAII</c>):
    /// <c>groups[] { id, parameters[] }</c>, <c>modules[] { id, key }</c>, <c>waits[] { module, wait, parameters[] }</c>.
    /// Parameter ids and wait names are checked against the AI when the inspector starts (unknown ones are skipped).
    /// </summary>
    public static class AiInspectorCatalogSerializer
    {
        /// <summary>Format version.</summary>
        public const int FormatVersion = 1;

        /// <summary>Format name.</summary>
        public const string Format = "populous.ai.inspector";

        /// <summary>Binary container kind.</summary>
        public static readonly BJFourCC Kind = new BJFourCC("PAII");

        private static readonly string[] RootKeys = { ContentDocument.FormatKey, ContentDocument.VersionKey, "groups", "modules", "waits" };
        private static readonly string[] GroupKeys = { "id", "parameters" };
        private static readonly string[] ModuleKeys = { "id", "key" };
        private static readonly string[] WaitKeys = { "module", "wait", "parameters" };

        /// <summary>The DOM of <paramref name="value"/>.</summary>
        public static BJObject ToDom(AiInspectorCatalog value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            BJObject root = ContentDocument.NewRoot(Format, FormatVersion);
            var groups = new BJArray(value.Groups.Count);
            foreach (AiInspectorGroup group in value.Groups)
            {
                var dom = new BJObject();
                dom.Add("id", group.Id);
                dom.Add("parameters", Strings(group.Parameters));
                groups.Add(dom);
            }

            root.Add("groups", groups);
            var modules = new BJArray(value.Modules.Count);
            foreach (AiInspectorModule module in value.Modules)
            {
                var dom = new BJObject();
                dom.Add("id", module.Id);
                dom.Add("key", module.Key);
                modules.Add(dom);
            }

            root.Add("modules", modules);
            var waits = new BJArray(value.Waits.Count);
            foreach (AiInspectorWait wait in value.Waits)
            {
                var dom = new BJObject();
                dom.Add("module", wait.Module);
                dom.Add("wait", wait.Wait);
                dom.Add("parameters", Strings(wait.Parameters));
                waits.Add(dom);
            }

            root.Add("waits", waits);
            return root;
        }

        /// <summary>Reads a catalog from its DOM.</summary>
        /// <exception cref="ContentFormatException">Malformed content (duplicate group, module id or wait entry).</exception>
        public static AiInspectorCatalog FromDom(BJObject root, ContentTrust trust)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            ContentDocument.ReadVersion(root, Format, FormatVersion);
            DomFields.CheckKeys(root, string.Empty, trust, RootKeys);
            var groups = new List<AiInspectorGroup>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            BJArray array = DomFields.OptionalArray(root, "groups", string.Empty);
            for (int i = 0; array != null && i < array.Count; i++)
            {
                string path = DomFields.Index("groups", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, GroupKeys);
                string id = DomFields.RequiredString(dom, "id", path);
                if (!seen.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate group \"" + id + "\"");
                }

                groups.Add(new AiInspectorGroup(id, ReadStrings(dom, "parameters", path)));
            }

            var modules = new List<AiInspectorModule>();
            var ids = new HashSet<int>();
            var moduleKeys = new HashSet<string>(StringComparer.Ordinal);
            array = DomFields.OptionalArray(root, "modules", string.Empty);
            for (int i = 0; array != null && i < array.Count; i++)
            {
                string path = DomFields.Index("modules", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, ModuleKeys);
                int id = DomFields.RequiredInt(dom, "id", path, 1, ushort.MaxValue);
                if (!ids.Add(id))
                {
                    throw new ContentFormatException(DomFields.Path(path, "id"), "duplicate module " + id);
                }

                string key = DomFields.RequiredString(dom, "key", path);
                if (!moduleKeys.Add(key))
                {
                    throw new ContentFormatException(DomFields.Path(path, "key"), "duplicate module key " + key);
                }

                modules.Add(new AiInspectorModule(id, key));
            }

            var waits = new List<AiInspectorWait>();
            seen.Clear();
            array = DomFields.OptionalArray(root, "waits", string.Empty);
            for (int i = 0; array != null && i < array.Count; i++)
            {
                string path = DomFields.Index("waits", i);
                BJObject dom = DomFields.AsObject(array[i], path);
                DomFields.CheckKeys(dom, path, trust, WaitKeys);
                string module = DomFields.RequiredString(dom, "module", path);
                string wait = DomFields.RequiredString(dom, "wait", path);
                if (!seen.Add(module + "/" + wait))
                {
                    throw new ContentFormatException(path, "duplicate wait \"" + module + "/" + wait + "\"");
                }

                waits.Add(new AiInspectorWait(module, wait, ReadStrings(dom, "parameters", path)));
            }

            return new AiInspectorCatalog(groups, modules, waits);
        }

        /// <summary>Indented JSON.</summary>
        public static string ToJson(AiInspectorCatalog value) => ContentJson.Write(ToDom(value));

        /// <summary>Reads JSON.</summary>
        public static AiInspectorCatalog FromJson(string json, ContentTrust trust) => FromDom(ContentJson.Read(json, trust), trust);

        /// <summary>The baked container.</summary>
        public static byte[] ToBinary(AiInspectorCatalog value) => ContentContainer.Encode(ToDom(value), Kind, FormatVersion);

        /// <summary>Reads the baked container.</summary>
        public static AiInspectorCatalog FromBinary(ReadOnlySpan<byte> file, ContentTrust trust) =>
            FromDom(ContentContainer.Decode(file, Kind, trust), trust);

        private static BJArray Strings(IReadOnlyList<string> values)
        {
            var array = new BJArray(values.Count);
            foreach (string value in values)
            {
                array.Add(value);
            }

            return array;
        }

        private static List<string> ReadStrings(BJObject dom, string key, string path)
        {
            var list = new List<string>();
            BJArray array = DomFields.OptionalArray(dom, key, path);
            for (int i = 0; array != null && i < array.Count; i++)
            {
                list.Add(DomFields.AsString(array[i], DomFields.Index(DomFields.Path(path, key), i)));
            }

            return list;
        }
    }
}
