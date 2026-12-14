using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>
    /// Draws headers, component icons, warnings and an active toggle over the Hierarchy window. It only draws; the
    /// toggle is the single action that changes a scene, and it is undoable.
    /// </summary>
    [InitializeOnLoad]
    internal static class HierarchyDecoration
    {
        private const float IconSize = 16f;
        private const float ToggleWidth = 18f;
        private const float MarkerSize = 4f;

        private static readonly Dictionary<int, HierarchyEntry> Entries = new Dictionary<int, HierarchyEntry>();
        private static GUIStyle _header;

        static HierarchyDecoration()
        {
            EditorApplication.hierarchyWindowItemOnGUI += Draw;
            EditorApplication.hierarchyChanged += Entries.Clear;
            Undo.undoRedoPerformed += Entries.Clear;
        }

        [MenuItem("GameObject/Unity Architect/Hierarchy Header", false, 10)]
        private static void CreateHeader(MenuCommand command)
        {
            GameObject header = new GameObject("--- Header ---");
            GameObjectUtility.SetParentAndAlign(header, command.context as GameObject);
            StageUtility.PlaceGameObjectInCurrentStage(header);
            Undo.RegisterCreatedObjectUndo(header, "Create Hierarchy Header");
            Selection.activeGameObject = header;
        }

        private static void Draw(int instanceId, Rect row)
        {
            if (!HierarchySettings.Enabled ||
                !(EditorUtility.EntityIdToObject(instanceId) is GameObject target))
            {
                return;
            }

            if (!Entries.TryGetValue(instanceId, out HierarchyEntry entry))
            {
                entry = HierarchyEntry.Capture(target);
                Entries.Add(instanceId, entry);
            }

            if (HierarchySettings.Headers && entry.Header != null)
            {
                DrawHeader(row, entry.Header, instanceId);
                return;
            }

            if (HierarchySettings.ArchitectureMarkers && entry.IsArchitecture)
            {
                Rect marker = new Rect(row.x - MarkerSize * 4f, row.center.y - MarkerSize * 0.5f, MarkerSize, MarkerSize);
                EditorGUI.DrawRect(marker, new Color(0.20f, 0.58f, 0.95f, 1f));
            }

            DrawRight(row, target, entry);
        }

        private static void DrawRight(Rect row, GameObject target, HierarchyEntry entry)
        {
            float right = row.xMax;
            if (HierarchySettings.ActiveToggle)
            {
                right -= ToggleWidth;
                bool active = GUI.Toggle(new Rect(right, row.y, ToggleWidth, row.height), target.activeSelf, GUIContent.none);
                if (active != target.activeSelf)
                {
                    Undo.RecordObject(target, "Toggle Active");
                    target.SetActive(active);
                    EditorUtility.SetDirty(target);
                }
            }

            if (HierarchySettings.MissingScripts && entry.MissingScripts > 0)
            {
                right -= IconSize;
                GUIContent warning = new GUIContent(EditorGUIUtility.IconContent("console.warnicon.sml").image,
                    entry.MissingScripts + " missing script(s)");
                GUI.Label(new Rect(right, row.y, IconSize, row.height), warning);
            }

            if (!HierarchySettings.ComponentIcons)
            {
                return;
            }

            for (int index = entry.Icons.Count - 1; index >= 0 && right - IconSize > row.x + 120f; index--)
            {
                right -= IconSize;
                GUI.Label(new Rect(right, row.y, IconSize, row.height), entry.Icons[index], GUIStyle.none);
            }
        }

        private static void DrawHeader(Rect row, string title, int instanceId)
        {
            bool selected = System.Array.IndexOf(Selection.entityIds, (EntityId)instanceId) >= 0;
            Color band = EditorGUIUtility.isProSkin ? new Color(0.17f, 0.17f, 0.17f, 1f) : new Color(0.68f, 0.68f, 0.68f, 1f);
            if (selected)
            {
                band = new Color(0.17f, 0.36f, 0.53f, 1f);
            }

            Rect full = Rect.MinMaxRect(row.x, row.y, row.xMax + 16f, row.yMax);
            EditorGUI.DrawRect(full, band);
            _header ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(full, title.ToUpperInvariant(), _header);
        }
    }
}
