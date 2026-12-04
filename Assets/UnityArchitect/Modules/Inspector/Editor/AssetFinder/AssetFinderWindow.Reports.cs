using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    public sealed partial class AssetFinderWindow
    {
        private string _search = string.Empty;
        private string _searchType = AnyType;
        private string[] _types;
        private List<string> _results;
        private List<ReferenceSite> _missing;
        private List<string> _unused;
        private Vector2 _searchScroll;
        private Vector2 _missingScroll;
        private Vector2 _unusedScroll;

        private const string AnyType = "Any type";

        private void ResetResults()
        {
            _types = null;
            _results = null;
            _missing = null;
            _unused = null;
            _selectedUser = string.Empty;
            _sites.Clear();
        }

        private void DrawSearch()
        {
            _types ??= new[] { AnyType }.Concat(_index.Assets.Select(AssetCatalogQueries.TypeName)
                .Distinct().OrderBy(name => name, StringComparer.Ordinal)).ToArray();
            using (EditorUiPage.Card())
            {
                EditorGUI.BeginChangeCheck();
                _search = EditorGUILayout.TextField("Name, path or address", _search);
                int selected = Mathf.Max(0, Array.IndexOf(_types, _searchType));
                _searchType = _types[EditorGUILayout.Popup("Type", selected, _types)];
                if (EditorGUI.EndChangeCheck() || _results == null)
                {
                    _results = Search(_search, _searchType);
                    _status = _results.Count + " matching assets.";
                }
            }

            DrawPathList(_results, ref _searchScroll, "No asset matches.");
        }

        private List<string> Search(string text, string type)
        {
            string wanted = text.Trim();
            return _index.Assets
                .Where(path => wanted.Length == 0 || path.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    _addresses.TryGetValue(path, out string address) &&
                    address.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0)
                .Where(path => type == AnyType || AssetCatalogQueries.TypeName(path) == type)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private void DrawMissing()
        {
            using (EditorUiPage.Card())
            {
                EditorUiPage.Hint("Reads every prefab and ScriptableObject, plus the scenes that are open.");
                if (EditorUiLayout.PrimaryButton("Scan For Missing References"))
                {
                    _missing = ScanMissing();
                    GUIUtility.ExitGUI();
                }
            }

            if (_missing == null)
            {
                return;
            }

            _missingScroll = EditorGUILayout.BeginScrollView(_missingScroll);
            if (_missing.Count == 0)
            {
                EditorUiPage.Hint("No missing reference or script found in what was scanned.");
            }

            foreach (IGrouping<string, ReferenceSite> group in _missing.Take(MaximumRows).GroupBy(site => site.AssetPath))
            {
                if (DrawAssetRow(group.Key, false))
                {
                    EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(group.Key));
                }

                foreach (ReferenceSite site in group)
                {
                    DrawSite(site);
                }
            }

            DrawOverflow(_missing.Count);
            EditorGUILayout.EndScrollView();
        }

        private List<ReferenceSite> ScanMissing()
        {
            List<string> paths = _index.Assets
                .Where(path => path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                .ToList();
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (scene.isLoaded && !string.IsNullOrEmpty(scene.path))
                {
                    paths.Add(scene.path);
                }
            }

            List<ReferenceSite> found = new List<ReferenceSite>();
            try
            {
                for (int index = 0; index < paths.Count; index++)
                {
                    if (index % 20 == 0 && EditorUtility.DisplayCancelableProgressBar(
                            "Missing References", paths[index], (float)index / paths.Count))
                    {
                        _status = "Scan cancelled after " + index + " of " + paths.Count + " assets.";
                        return found;
                    }

                    ReferenceLocator.CollectMissing(paths[index], found);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            _status = found.Count + " missing references in " + paths.Count + " assets.";
            return found;
        }

        private void DrawUnused()
        {
            _unused ??= AssetCatalogQueries.UnusedCandidates(_index, _addresses.Keys);
            EditorGUILayout.HelpBox(
                "Review before deleting. These assets have no serialized reference, are not Addressable and are outside " +
                "Resources, Editor, Plugins and StreamingAssets. Code that loads by path or GUID is not visible.",
                MessageType.Warning);
            DrawPathList(_unused, ref _unusedScroll, "Every indexed asset is referenced or loaded by a known path.");
        }

        private void DrawPathList(List<string> paths, ref Vector2 scroll, string empty)
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (paths.Count == 0)
            {
                EditorUiPage.Hint(empty);
            }

            foreach (IGrouping<string, string> group in GroupByType(paths))
            {
                GUILayout.Label(ObjectNames.NicifyVariableName(group.Key), EditorStyles.miniBoldLabel);
                foreach (string path in group)
                {
                    if (DrawAssetRow(path, false))
                    {
                        Inspect(AssetDatabase.LoadMainAssetAtPath(path));
                        GUIUtility.ExitGUI();
                    }
                }
            }

            DrawOverflow(paths.Count);
            EditorGUILayout.EndScrollView();
        }
    }
}
