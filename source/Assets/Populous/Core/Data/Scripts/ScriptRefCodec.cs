using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;

namespace Populous.Data.Scripts
{
    /// <summary>
    /// <see cref="ScriptRef"/> ⇄ DOM: <c>{ "id": "campaign/door", "params": { "opens": "gate-1", "waves": 3 } }</c>.
    /// <c>params</c> is omitted when empty; values are integers or texts. Shared by every serializer that stores scripts.
    /// </summary>
    public static class ScriptRefCodec
    {
        private const string IdKey = "id";
        private const string ParamsKey = "params";
        private static readonly string[] Keys = { IdKey, ParamsKey };

        /// <summary>The DOM of a script reference (not <see cref="ScriptRef.None"/>).</summary>
        public static BJObject ToDom(ScriptRef script)
        {
            if (script.IsNone)
            {
                throw new ArgumentException("ScriptRef.None has no DOM form; omit the field instead", nameof(script));
            }

            var dom = new BJObject();
            dom.Add(IdKey, script.Script);
            if (script.Parameters.Count > 0)
            {
                var parameters = new BJObject(script.Parameters.Count);
                for (int i = 0; i < script.Parameters.Count; i++)
                {
                    KeyValuePair<string, ScriptParameter> parameter = script.Parameters[i];
                    if (parameter.Value.IsInt)
                    {
                        parameters.Add(parameter.Key, parameter.Value.Int);
                    }
                    else
                    {
                        parameters.Add(parameter.Key, parameter.Value.Text);
                    }
                }

                dom.Add(ParamsKey, parameters);
            }

            return dom;
        }

        /// <summary>Reads a script reference.</summary>
        /// <exception cref="ContentFormatException">Missing or invalid id, or a parameter that is neither an integer nor a text.</exception>
        public static ScriptRef FromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, Keys);
            string id = DomFields.RequiredString(dom, IdKey, path);
            if (!ScriptRef.IsValidScriptId(id))
            {
                throw new ContentFormatException(DomFields.Path(path, IdKey), "invalid script id \"" + id + "\"");
            }

            BJObject parametersDom = DomFields.OptionalObject(dom, ParamsKey, path);
            if (parametersDom == null || parametersDom.Count == 0)
            {
                return new ScriptRef(id);
            }

            string parametersPath = DomFields.Path(path, ParamsKey);
            var parameters = new List<KeyValuePair<string, ScriptParameter>>(parametersDom.Count);
            for (int i = 0; i < parametersDom.Count; i++)
            {
                string key = parametersDom.KeyAt(i);
                string valuePath = DomFields.Path(parametersPath, key);
                if (!ScriptRef.IsValidParameterKey(key))
                {
                    throw new ContentFormatException(valuePath, "invalid parameter name");
                }

                BJValue value = parametersDom.ValueAt(i);
                ScriptParameter parameter = value.IsString
                    ? ScriptParameter.FromText(value.AsString())
                    : ScriptParameter.FromInt(DomFields.AsLong(value, valuePath));
                parameters.Add(new KeyValuePair<string, ScriptParameter>(key, parameter));
            }

            return new ScriptRef(id, parameters);
        }

        /// <summary>Reads an optional field holding a script; <see cref="ScriptRef.None"/> when absent.</summary>
        public static ScriptRef OptionalField(BJObject owner, string key, string path, ContentTrust trust)
        {
            BJObject dom = DomFields.OptionalObject(owner, key, path);
            return dom == null ? ScriptRef.None : FromDom(dom, DomFields.Path(path, key), trust);
        }

        /// <summary>Reads an optional array of scripts; empty when absent.</summary>
        public static ScriptRef[] OptionalList(BJObject owner, string key, string path, ContentTrust trust)
        {
            BJArray array = DomFields.OptionalArray(owner, key, path);
            if (array == null || array.Count == 0)
            {
                return Array.Empty<ScriptRef>();
            }

            string listPath = DomFields.Path(path, key);
            var scripts = new ScriptRef[array.Count];
            for (int i = 0; i < scripts.Length; i++)
            {
                string elementPath = DomFields.Index(listPath, i);
                scripts[i] = FromDom(DomFields.AsObject(array[i], elementPath), elementPath, trust);
            }

            return scripts;
        }

        /// <summary>Writes a list of scripts under <paramref name="key"/>, or nothing when it is empty.</summary>
        public static void AddList(BJObject owner, string key, IReadOnlyList<ScriptRef> scripts)
        {
            if (scripts == null || scripts.Count == 0)
            {
                return;
            }

            var array = new BJArray(scripts.Count);
            for (int i = 0; i < scripts.Count; i++)
            {
                array.Add(ToDom(scripts[i]));
            }

            owner.Add(key, array);
        }
    }
}
