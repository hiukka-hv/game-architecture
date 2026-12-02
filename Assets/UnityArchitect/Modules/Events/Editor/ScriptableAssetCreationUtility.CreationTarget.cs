using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityEditor.Compilation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    internal static partial class ScriptableAssetCreationUtility
    {
        internal sealed class CreationTarget
        {
            private readonly Object _target;
            private readonly string _path;
            private readonly Type _fieldType;
            private readonly EditorUiSelectionSnapshot _snapshot;

            internal CreationTarget(Object target, string path, Type fieldType)
            {
                _target = target;
                _path = path;
                _fieldType = fieldType;
                _snapshot = new EditorUiSelectionSnapshot(target);
            }

            internal bool CanAssign(Type assetType)
            {
                if (_target == null || !_snapshot.IsCurrent() || assetType == null ||
                    _fieldType == null || !_fieldType.IsAssignableFrom(assetType))
                {
                    return false;
                }
                using (SerializedObject serialized = new SerializedObject(_target))
                {
                    SerializedProperty property = serialized.FindProperty(_path);
                    return CanMutate(property);
                }
            }

            internal bool TryAssign(ScriptableObject asset)
            {
                if (asset == null || !CanAssign(asset.GetType()))
                {
                    return false;
                }
                using (SerializedObject serialized = new SerializedObject(_target))
                {
                    serialized.FindProperty(_path).objectReferenceValue = asset;
                    serialized.ApplyModifiedProperties();
                }
                EditorUtility.SetDirty(_target);
                return true;
            }
        }
    }
}
