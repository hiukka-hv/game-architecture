using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UnityArchitect.Platforms.Unity.Input.Editor
{
    [InitializeOnLoad]
    internal static class InputReferenceEditorUtility
    {
        private static Snapshot _snapshot;

        static InputReferenceEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateCache;
        }

        internal static bool TryGetCachedMapOptions(out Option[] options)
        {
            options = _snapshot?.Maps ?? Array.Empty<Option>();
            return _snapshot != null;
        }

        internal static bool TryGetCachedActionOptions(
            string mapId,
            out Option[] options)
        {
            if (_snapshot == null)
            {
                options = Array.Empty<Option>();
                return false;
            }

            options = FilterActions(_snapshot.Actions, mapId);
            return true;
        }

        internal static Option[] GetMapOptions() => GetSnapshot().Maps;

        internal static Option[] GetActionOptions(string mapId) =>
            FilterActions(GetSnapshot().Actions, mapId);

        internal static int CountMatches(Option[] options, string value)
        {
            int count = 0;
            for (int index = 0; index < options.Length; index++)
            {
                if (string.Equals(
                        options[index].Value,
                        value,
                        StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        internal static bool MatchesSearch(
            string value,
            string display,
            string detail,
            string search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            return Contains(value, search) ||
                   Contains(display, search) ||
                   Contains(detail, search);
        }

        internal static object GetSnapshotForTests() => GetSnapshot();

        internal static SerializedProperty FindSibling(
            SerializedProperty property,
            string siblingName)
        {
            string path = property.propertyPath;
            int separator = path.LastIndexOf('.');
            string siblingPath = separator < 0
                ? siblingName
                : path.Substring(0, separator + 1) + siblingName;
            return property.serializedObject.FindProperty(siblingPath);
        }

        internal static void ApplySelection(
            UnityEngine.Object[] targets,
            string propertyPath,
            string value)
        {
            Undo.RecordObjects(targets, "Select Input Reference");
            for (int index = 0; index < targets.Length; index++)
            {
                UnityEngine.Object target = targets[index];
                if (target == null)
                {
                    continue;
                }

                SerializedObject serialized = new SerializedObject(target);
                serialized.Update();
                SerializedProperty property =
                    serialized.FindProperty(propertyPath);
                if (property == null ||
                    property.propertyType != SerializedPropertyType.String)
                {
                    continue;
                }

                property.stringValue = value ?? string.Empty;
                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }

        internal static void InvalidateCache()
        {
            _snapshot = null;
        }

        private static Snapshot GetSnapshot() => _snapshot ??= BuildSnapshot();

        private static Snapshot BuildSnapshot()
        {
            List<Option> maps = new List<Option>();
            List<ActionOption> actions = new List<ActionOption>();
            string[] guids = AssetDatabase.FindAssets("t:InputActionAsset");
            Array.Sort(guids, StringComparer.Ordinal);

            for (int assetIndex = 0;
                 assetIndex < guids.Length;
                 assetIndex++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[assetIndex]);
                InputActionAsset asset =
                    AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
                if (asset == null)
                {
                    continue;
                }

                foreach (InputActionMap map in asset.actionMaps)
                {
                    maps.Add(new Option(
                        map.name,
                        map.name,
                        $"{asset.name}  ·  {path}"));

                    foreach (InputAction action in map.actions)
                    {
                        actions.Add(new ActionOption(
                            map.name,
                            new Option(
                                action.name,
                                action.name,
                                $"{asset.name}  ·  {map.name}  ·  " +
                                action.type)));
                    }
                }
            }

            maps.Sort(CompareOptions);
            actions.Sort((left, right) =>
            {
                int mapComparison = string.Compare(
                    left.MapId,
                    right.MapId,
                    StringComparison.OrdinalIgnoreCase);
                return mapComparison != 0
                    ? mapComparison
                    : CompareOptions(left.Option, right.Option);
            });
            return new Snapshot(maps.ToArray(), actions.ToArray());
        }

        private static Option[] FilterActions(
            ActionOption[] actions,
            string mapId)
        {
            if (string.IsNullOrWhiteSpace(mapId))
            {
                return Array.Empty<Option>();
            }

            List<Option> options = new List<Option>();
            for (int index = 0; index < actions.Length; index++)
            {
                if (string.Equals(
                        actions[index].MapId,
                        mapId,
                        StringComparison.Ordinal))
                {
                    options.Add(actions[index].Option);
                }
            }

            return options.ToArray();
        }

        private static int CompareOptions(Option left, Option right) =>
            string.Compare(
                left.Display,
                right.Display,
                StringComparison.OrdinalIgnoreCase);

        private static bool Contains(string value, string search) =>
            !string.IsNullOrEmpty(value) &&
            value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;

        internal readonly struct Option
        {
            public string Value { get; }
            public string Display { get; }
            public string Detail { get; }

            public Option(string value, string display, string detail)
            {
                Value = value ?? string.Empty;
                Display = display ?? Value;
                Detail = detail ?? string.Empty;
            }
        }

        private readonly struct ActionOption
        {
            public string MapId { get; }
            public Option Option { get; }

            public ActionOption(string mapId, Option option)
            {
                MapId = mapId;
                Option = option;
            }
        }

        private sealed class Snapshot
        {
            public Option[] Maps { get; }
            public ActionOption[] Actions { get; }

            public Snapshot(Option[] maps, ActionOption[] actions)
            {
                Maps = maps;
                Actions = actions;
            }
        }
    }
}
