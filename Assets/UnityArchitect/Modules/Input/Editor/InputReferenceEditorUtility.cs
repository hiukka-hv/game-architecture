using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityArchitect.Platforms.Unity.EditorUi;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Input.Tests")]

namespace UnityArchitect.Platforms.Unity.Input.Editor
{
    [InitializeOnLoad]
    internal static class InputReferenceEditorUtility
    {
        private static readonly Dictionary<
            Option[],
            Dictionary<string, MatchInfo>> MatchCache =
                new Dictionary<Option[], Dictionary<string, MatchInfo>>();

        private static Snapshot _snapshot;
        private static bool _refreshScheduled;

        static InputReferenceEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateCache;
            Undo.undoRedoPerformed += InvalidateCache;
            Undo.postprocessModifications += modifications =>
            {
                InvalidateCache();
                return modifications;
            };
            ScheduleCacheRefresh();
        }

        private static readonly Dictionary<InputActionAsset, Snapshot> ScopedSnapshots =
            new Dictionary<InputActionAsset, Snapshot>();

        internal static Option[] GetScopedOptions(InputActionAsset asset, string mapId = null,
            bool refresh = false)
        {
            if (asset == null)
            {
                return Array.Empty<Option>();
            }

            if (refresh || !ScopedSnapshots.TryGetValue(asset, out Snapshot snapshot))
            {
                if (ScopedSnapshots.TryGetValue(asset, out Snapshot previous))
                {
                    previous.ReleaseMatches();
                }
                snapshot = BuildSnapshot(asset);
                ScopedSnapshots[asset] = snapshot;
            }

            Snapshot current = ScopedSnapshots[asset];
            return mapId == null ? current.Maps :
                CountMatches(current.Maps, mapId) == 1
                    ? current.GetActionOptions(mapId) : Array.Empty<Option>();
        }

        internal static void DrawContext(ref Rect position, ref InputActionAsset asset)
        {
            float offset = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            using (EditorUiProperty.AuthoringBusyScope())
            {
                asset = (InputActionAsset)EditorGUI.ObjectField(
                    new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight),
                    "Input Asset Context", asset, typeof(InputActionAsset), false);
            }
            position.y += offset;
            position.height -= offset;
        }

        internal static bool TryApplySelection(UnityEngine.Object[] targets, string propertyPath,
            string value, InputActionAsset asset, string assetJson,
            EditorUiSelectionSnapshot targetSnapshot, string mapPath = null, string mapId = null)
        {
            if (asset == null || !targetSnapshot.IsCurrent() || asset.ToJson() != assetJson ||
                CountMatches(GetScopedOptions(asset, mapId, true), value) != 1)
            {
                return false;
            }

            foreach (UnityEngine.Object target in targets)
            {
                using (SerializedObject owner = new SerializedObject(target))
                {
                    if (mapPath != null && owner.FindProperty(mapPath)?.stringValue != mapId)
                    {
                        return false;
                    }
                }
            }

            ApplySelection(targets, propertyPath, value);
            return true;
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

            options = _snapshot.GetActionOptions(mapId);
            return true;
        }

        internal static Option[] GetMapOptions() => GetSnapshot().Maps;

        internal static Option[] GetActionOptions(string mapId) =>
            GetSnapshot().GetActionOptions(mapId);

        internal static int CountMatches(Option[] options, string value)
        {
            if (options != null &&
                MatchCache.TryGetValue(
                    options,
                    out Dictionary<string, MatchInfo> matches) &&
                !string.IsNullOrEmpty(value) &&
                matches.TryGetValue(value, out MatchInfo match))
            {
                return match.Count;
            }

            return 0;
        }

        internal static bool TryGetUniqueOption(
            Option[] options,
            string value,
            out Option option)
        {
            if (options != null &&
                MatchCache.TryGetValue(
                    options,
                    out Dictionary<string, MatchInfo> matches) &&
                !string.IsNullOrEmpty(value) &&
                matches.TryGetValue(value, out MatchInfo match) &&
                match.Count == 1)
            {
                option = match.Option;
                return true;
            }

            option = default;
            return false;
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
            string siblingPath = GetSiblingPath(
                property.propertyPath,
                siblingName);
            return property.serializedObject.FindProperty(siblingPath);
        }

        internal static string GetSiblingPath(
            string path,
            string siblingName)
        {
            int separator = path.LastIndexOf('.');
            return separator < 0
                ? siblingName
                : path.Substring(0, separator + 1) + siblingName;
        }

        internal static void ApplySelection(
            UnityEngine.Object[] targets,
            string propertyPath,
            string value)
        {
            EditorUiProperty.ApplyStringToTargets(
                targets,
                propertyPath,
                value,
                "Select Input Reference");
        }

        internal static void InvalidateCache()
        {
            _snapshot = null;
            ScopedSnapshots.Clear();
            MatchCache.Clear();
            ScheduleCacheRefresh();
        }

        private static Snapshot GetSnapshot()
        {
            if (_snapshot != null)
            {
                return _snapshot;
            }

            EditorApplication.delayCall -= RefreshCache;
            _refreshScheduled = false;
            _snapshot = BuildSnapshot();
            return _snapshot;
        }

        private static void ScheduleCacheRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RefreshCache;
        }

        private static void RefreshCache()
        {
            EditorApplication.delayCall -= RefreshCache;
            _refreshScheduled = false;
            _snapshot = BuildSnapshot();
        }

        private static Snapshot BuildSnapshot(InputActionAsset selectedAsset = null)
        {
            List<Option> maps = new List<Option>();
            Dictionary<string, List<Option>> actionsByMap =
                new Dictionary<string, List<Option>>(StringComparer.Ordinal);
            string[] guids = selectedAsset != null
                ? new[] { AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(selectedAsset)) }
                : AssetDatabase.FindAssets("t:InputActionAsset");
            Array.Sort(guids, StringComparer.Ordinal);

            for (int assetIndex = 0;
                 assetIndex < guids.Length;
                 assetIndex++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[assetIndex]);
                InputActionAsset asset = selectedAsset != null ? selectedAsset :
                    AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
                if (asset != null)
                {
                    CollectAssetOptions(asset, path, maps, actionsByMap);
                }
            }

            maps.Sort(CompareOptions);
            Dictionary<string, Option[]> actionOptionsByMap =
                new Dictionary<string, Option[]>(
                    actionsByMap.Count,
                    StringComparer.Ordinal);
            foreach (KeyValuePair<string, List<Option>> entry in actionsByMap)
            {
                entry.Value.Sort(CompareOptions);
                Option[] actionOptions = entry.Value.ToArray();
                actionOptionsByMap.Add(entry.Key, actionOptions);
                CacheMatches(actionOptions);
            }

            Option[] mapOptions = maps.ToArray();
            CacheMatches(mapOptions);
            return new Snapshot(mapOptions, actionOptionsByMap);
        }

        private static void CollectAssetOptions(InputActionAsset asset, string path, List<Option> maps,
            Dictionary<string, List<Option>> actionsByMap)
        {
            foreach (InputActionMap map in asset.actionMaps)
            {
                maps.Add(new Option(
                    map.name,
                    map.name,
                    $"{asset.name}  ·  {path}"));

                foreach (InputAction action in map.actions)
                {
                    if (!actionsByMap.TryGetValue(
                            map.name,
                            out List<Option> actionOptions))
                    {
                        actionOptions = new List<Option>();
                        actionsByMap.Add(map.name, actionOptions);
                    }

                    actionOptions.Add(new Option(
                        action.name,
                        action.name,
                        $"{asset.name}  ·  {map.name}  ·  " +
                        action.type));
                }
            }
        }

        private static void CacheMatches(Option[] options)
        {
            Dictionary<string, MatchInfo> matches =
                new Dictionary<string, MatchInfo>(StringComparer.Ordinal);
            for (int index = 0; index < options.Length; index++)
            {
                Option option = options[index];
                if (matches.TryGetValue(
                        option.Value,
                        out MatchInfo existing))
                {
                    matches[option.Value] = new MatchInfo(
                        existing.Option,
                        existing.Count + 1);
                }
                else
                {
                    matches.Add(option.Value, new MatchInfo(option, 1));
                }
            }

            MatchCache[options] = matches;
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

        private readonly struct MatchInfo
        {
            public Option Option { get; }
            public int Count { get; }

            public MatchInfo(Option option, int count)
            {
                Option = option;
                Count = count;
            }
        }

        private sealed class Snapshot
        {
            private readonly Dictionary<string, Option[]> _actionsByMap;

            public Option[] Maps { get; }

            public Snapshot(
                Option[] maps,
                Dictionary<string, Option[]> actionsByMap)
            {
                Maps = maps;
                _actionsByMap = actionsByMap;
            }

            public void ReleaseMatches()
            {
                MatchCache.Remove(Maps);
                foreach (Option[] options in _actionsByMap.Values)
                {
                    MatchCache.Remove(options);
                }
            }

            public Option[] GetActionOptions(string mapId)
            {
                if (string.IsNullOrWhiteSpace(mapId) ||
                    !_actionsByMap.TryGetValue(
                        mapId,
                        out Option[] options))
                {
                    return Array.Empty<Option>();
                }

                return options;
            }
        }
    }
}
