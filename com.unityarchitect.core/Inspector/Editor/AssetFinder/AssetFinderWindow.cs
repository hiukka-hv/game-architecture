using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>
    /// Shows who uses an asset and what it uses, searches assets, and reports broken references and assets nothing
    /// appears to use. It reads the project only; nothing is moved or deleted.
    /// </summary>
    public sealed partial class AssetFinderWindow : EditorWindow
    {
        private const int MaximumRows = 400;
        private static readonly string[] TabLabels = { "References", "Search", "Missing", "Unused" };

        private int _tab;
        private AssetReferenceIndex _index;
        private int _indexRevision;
        private Dictionary<string, string> _addresses = new Dictionary<string, string>();
        private string _status = "Build the index to start.";

        [MenuItem("Tools/Unity Architect/Assets/Asset Finder")]
        public static void Open()
        {
            AssetFinderWindow window = GetWindow<AssetFinderWindow>();
            window.titleContent = new GUIContent("Asset Finder");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.Show();
        }

        [MenuItem("Assets/Find References In Project", false, 25)]
        private static void FindForSelection()
        {
            UnityEngine.Object selected = Selection.activeObject;
            Open();
            GetWindow<AssetFinderWindow>().Inspect(selected);
        }

        [MenuItem("Assets/Find References In Project", true)]
        private static bool CanFindForSelection()
        {
            return Selection.activeObject != null && AssetDatabase.Contains(Selection.activeObject);
        }

        private void OnGUI()
        {
            using (EditorUiPage.Page())
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
            EditorUiLayout.DrawPageHeader("Asset Finder",
                "Find what uses an asset, search the project, and review broken or unused references.");
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawIndexBar();
            _tab = EditorUiPage.Tabs(_tab, TabLabels);
            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
            {
                DrawTab();
            }

            using (new EditorGUILayout.HorizontalScope(EditorUiStyles.Row))
            {
                GUILayout.Label(_status, EditorUiStyles.Status);
            }
        }

        private void DrawIndexBar()
        {
            using (EditorUiPage.Card())
            using (new EditorGUILayout.HorizontalScope())
            {
                bool stale = _index != null && _indexRevision != AssetReferenceIndexWatcher.Revision;
                string state = _index == null ? "No index yet" :
                    _index.Count + " assets indexed" + (stale ? " · assets changed since" : string.Empty);
                GUILayout.Label(state, stale ? EditorStyles.boldLabel : EditorStyles.label);
                GUILayout.FlexibleSpace();
                if (EditorUiLayout.CompactButton(_index == null ? "Build Index" : "Rebuild", EditorUiMetrics.StandardActionWidth))
                {
                    BuildIndex();
                    GUIUtility.ExitGUI();
                }
            }
        }

        private void DrawTab()
        {
            if (_index == null)
            {
                EditorUiPage.Hint("The index records which asset references which. Building it reads the whole project.");
                return;
            }

            switch (_tab)
            {
                case 0:
                    DrawReferences();
                    break;
                case 1:
                    DrawSearch();
                    break;
                case 2:
                    DrawMissing();
                    break;
                default:
                    DrawUnused();
                    break;
            }
        }

        private void BuildIndex()
        {
            AssetReferenceIndex built = AssetReferenceIndex.Build();
            if (built == null)
            {
                _status = "Indexing cancelled.";
                return;
            }

            _index = built;
            _indexRevision = AssetReferenceIndexWatcher.Revision;
            _addresses = AssetCatalogQueries.Addresses();
            ResetResults();
            _status = "Indexed " + built.Count + " assets.";
        }

        private void Inspect(UnityEngine.Object asset)
        {
            _tab = 0;
            SetTarget(asset);
            if (_index == null)
            {
                BuildIndex();
            }

            Repaint();
        }

        // One clickable row: icon, file name, folder or address. Returns true when clicked.
        private bool DrawAssetRow(string path, bool selected)
        {
            Rect row = GUILayoutUtility.GetRect(0f, EditorUiMetrics.ListTwoLineHeight, GUILayout.ExpandWidth(true));
            if (selected)
            {
                EditorGUI.DrawRect(row, EditorUiStyles.SelectionFillColor);
            }

            Rect icon = new Rect(row.x + 2f, row.y + 6f, 30f, 30f);
            Texture image = AssetDatabase.GetCachedIcon(path);
            if (image != null)
            {
                GUI.DrawTexture(icon, image, ScaleMode.ScaleToFit);
            }

            Rect name = new Rect(icon.xMax + 6f, row.y + 3f, row.width - icon.width - 74f, EditorGUIUtility.singleLineHeight);
            int slash = path.LastIndexOf('/');
            GUI.Label(name, path.Substring(slash + 1), EditorUiStyles.ListPrimary);
            name.y += name.height;
            string detail = _addresses.TryGetValue(path, out string address)
                ? "address: " + address + "   ·   " + path.Substring(0, slash)
                : path.Substring(0, slash);
            GUI.Label(name, new GUIContent(detail, path), EditorUiStyles.ListSecondary);
            Rect ping = new Rect(row.xMax - 56f, row.y + 11f, 52f, EditorUiMetrics.ControlHeight);
            if (GUI.Button(ping, "Ping", EditorUiStyles.CompactButton))
            {
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
            }

            Event current = Event.current;
            if (current.type != EventType.MouseDown || !row.Contains(current.mousePosition))
            {
                return false;
            }

            if (current.clickCount == 2)
            {
                AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(path));
            }

            current.Use();
            return true;
        }

        private static IEnumerable<IGrouping<string, string>> GroupByType(IEnumerable<string> paths)
        {
            return paths.Take(MaximumRows)
                .GroupBy(AssetCatalogQueries.TypeName)
                .OrderBy(group => group.Key, StringComparer.Ordinal);
        }

        private static void DrawOverflow(int total)
        {
            if (total > MaximumRows)
            {
                EditorUiPage.Hint("Showing the first " + MaximumRows + " of " + total + "; narrow the search to see the rest.");
            }
        }
    }
}
