using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    public sealed partial class AssetFinderWindow
    {
        private UnityEngine.Object _target;
        private string _targetPath = string.Empty;
        private string _selectedUser = string.Empty;
        private List<ReferenceSite> _sites = new List<ReferenceSite>();
        private Vector2 _usedByScroll;
        private Vector2 _usesScroll;
        private Vector2 _siteScroll;

        private void SetTarget(UnityEngine.Object target)
        {
            _target = target;
            _targetPath = target == null ? string.Empty : AssetDatabase.GetAssetPath(target);
            _selectedUser = string.Empty;
            _sites.Clear();
        }

        private void DrawReferences()
        {
            using (EditorUiPage.Card())
            {
                UnityEngine.Object next = EditorGUILayout.ObjectField("Asset", _target, typeof(UnityEngine.Object), false);
                if (next != _target)
                {
                    SetTarget(next);
                }

                if (_targetPath.Length > 0)
                {
                    string address = _addresses.TryGetValue(_targetPath, out string found) ? "   ·   address: " + found : "";
                    EditorGUILayout.LabelField(" ", _targetPath + address, EditorStyles.miniLabel);
                }
            }

            if (_targetPath.Length == 0)
            {
                EditorUiPage.Hint("Pick an asset here, or right-click one in the Project window and choose " +
                    "\"Find References In Project\".");
                return;
            }

            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                float width = (position.width - 3f * EditorUiMetrics.OuterPadding) * 0.5f;
                DrawColumn("Used By", _index.UsedBy(_targetPath), ref _usedByScroll, width, true);
                GUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawColumn("Uses", _index.Uses(_targetPath), ref _usesScroll, width, false);
            }

            DrawSites();
        }

        private void DrawColumn(string title, IReadOnlyList<string> paths, ref Vector2 scroll, float width, bool locate)
        {
            using (EditorUiPage.Card(title + " (" + paths.Count + ")", GUILayout.Width(width), GUILayout.ExpandHeight(true)))
            {
                scroll = EditorGUILayout.BeginScrollView(scroll);
                if (paths.Count == 0)
                {
                    EditorUiPage.Hint(locate
                        ? "No asset references it directly. Code that loads it by name or address is not visible here."
                        : "It references no other asset.");
                }

                foreach (IGrouping<string, string> group in GroupByType(paths))
                {
                    GUILayout.Label(ObjectNames.NicifyVariableName(group.Key), EditorStyles.miniBoldLabel);
                    foreach (string path in group)
                    {
                        if (DrawAssetRow(path, locate && path == _selectedUser))
                        {
                            Choose(path, locate);
                        }
                    }
                }

                DrawOverflow(paths.Count);
                EditorGUILayout.EndScrollView();
            }
        }

        private void Choose(string path, bool locate)
        {
            if (!locate)
            {
                SetTarget(AssetDatabase.LoadMainAssetAtPath(path));
                GUIUtility.ExitGUI();
            }

            _selectedUser = path;
            _sites = ReferenceLocator.Find(path, _targetPath);
            GUIUtility.ExitGUI();
        }

        private void DrawSites()
        {
            if (_selectedUser.Length == 0)
            {
                return;
            }

            using (EditorUiPage.Card("Where in " + _selectedUser.Substring(_selectedUser.LastIndexOf('/') + 1),
                       GUILayout.Height(150f)))
            {
                if (!ReferenceLocator.CanInspect(_selectedUser))
                {
                    EditorUiPage.Hint("Open this scene to list the objects and fields that hold the reference.");
                    return;
                }

                _siteScroll = EditorGUILayout.BeginScrollView(_siteScroll);
                if (_sites.Count == 0)
                {
                    EditorUiPage.Hint("The dependency is indirect: no serialized field holds it directly.");
                }

                foreach (ReferenceSite site in _sites)
                {
                    DrawSite(site);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private static void DrawSite(ReferenceSite site)
        {
            using (new EditorGUILayout.HorizontalScope(EditorUiStyles.Row))
            {
                GUILayout.Label(site.Label, EditorUiStyles.ListPrimary);
                GUILayout.FlexibleSpace();
                if (site.Owner != null && EditorUiLayout.CompactButton("Select", EditorUiMetrics.CompactActionWidth))
                {
                    Selection.activeObject = site.Owner is Component component ? component.gameObject : site.Owner;
                    EditorGUIUtility.PingObject(Selection.activeObject);
                }
            }
        }
    }
}
