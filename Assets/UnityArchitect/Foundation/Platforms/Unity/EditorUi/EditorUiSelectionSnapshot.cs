using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.EditorUi
{
    /// <summary>Rejects delayed authoring callbacks after their serialized inputs change.</summary>
    public sealed class EditorUiSelectionSnapshot
    {
        private readonly UnityEngine.Object[] _objects;
        private readonly string[] _json;

        public EditorUiSelectionSnapshot(params UnityEngine.Object[] objects)
        {
            if (objects == null || objects.Length == 0)
            {
                throw new ArgumentException(
                    "Selection requires serialized owners.",
                    nameof(objects));
            }

            _objects = (UnityEngine.Object[])objects.Clone();
            _json = new string[_objects.Length];
            for (int index = 0; index < _objects.Length; index++)
            {
                if (_objects[index] == null)
                {
                    throw new ArgumentException(
                        "Selection owner is missing.",
                        nameof(objects));
                }

                _json[index] = EditorJsonUtility.ToJson(_objects[index]);
            }
        }

        public bool IsCurrent()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                return false;
            }

            for (int index = 0; index < _objects.Length; index++)
            {
                if (_objects[index] == null ||
                    !string.Equals(
                        _json[index],
                        EditorJsonUtility.ToJson(_objects[index]),
                        StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
