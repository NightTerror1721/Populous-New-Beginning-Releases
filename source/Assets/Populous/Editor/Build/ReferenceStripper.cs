using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Populous.Editor.Build
{
    /// <summary>Empties the references of an object to assets that the shareable build must not hold (plan F18.5.8).</summary>
    internal sealed class ReferenceStripper
    {
        private readonly ProvenanceMap _map;
        private readonly Dictionary<ScriptableObject, ScriptableObject> _copies = new Dictionary<ScriptableObject, ScriptableObject>();

        /// <summary>One that follows <paramref name="map"/>.</summary>
        public ReferenceStripper(ProvenanceMap map)
        {
            _map = map;
        }

        /// <summary>True when the asset in <paramref name="path"/> is not banned but leads to one that is.</summary>
        public bool LeadsToBanned(string path) =>
            !_map.IsBanned(path) && AssetDatabase.GetDependencies(path, true).Any(_map.IsBanned);

        /// <summary>
        /// Empties the references of <paramref name="target"/> to banned assets. A data asset of ours that leads to them (the look of
        /// the pointer: our numbers, the original's pictures) is replaced by a copy without them.
        /// </summary>
        /// <param name="target">The object.</param>
        /// <param name="copies">False for an asset, which cannot refer to a copy that is in no file: such a reference is an error.</param>
        /// <returns>How many references it changed.</returns>
        public int Strip(Object target, bool copies = true)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.GetIterator();
            int changed = 0;
            while (property.Next(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null)
                {
                    continue;
                }

                Object value = property.objectReferenceValue;
                string path = AssetDatabase.GetAssetPath(value);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                if (_map.IsBanned(path))
                {
                    property.objectReferenceValue = null;
                    changed++;
                }
                else if (value is ScriptableObject data && AssetDatabase.GetAssetPath(target) != path && LeadsToBanned(path))
                {
                    if (!copies)
                    {
                        throw new InvalidOperationException(AssetDatabase.GetAssetPath(target) + " leads to the original's assets through " + path);
                    }

                    property.objectReferenceValue = CopyOf(data);
                    changed++;
                }
            }

            if (changed > 0)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return changed;
        }

        // One copy for each: two that refer to each other end here.
        private ScriptableObject CopyOf(ScriptableObject data)
        {
            if (!_copies.TryGetValue(data, out ScriptableObject copy))
            {
                copy = Object.Instantiate(data);
                copy.name = data.name;
                _copies.Add(data, copy);
                Strip(copy);
            }

            return copy;
        }
    }
}
