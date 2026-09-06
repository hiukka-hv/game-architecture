using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingPlacementAsset), true)]
    public sealed class AdvertisingPlacementAssetEditor : UnityEditor.Editor
    {
        private SerializedProperty _placementKey;
        private SerializedProperty _autoPreload;
        private SerializedProperty _minimumIntervalSeconds;
        private SerializedProperty _maxShowsPerSession;
        private SerializedProperty _showConditions;
        private ReorderableList _showConditionList;

        private void OnEnable()
        {
            _placementKey = serializedObject.FindProperty("placementKey");
            _autoPreload = serializedObject.FindProperty("autoPreload");
            _minimumIntervalSeconds = serializedObject.FindProperty(
                "minimumIntervalSeconds");
            _maxShowsPerSession = serializedObject.FindProperty(
                "maxShowsPerSession");
            _showConditions = serializedObject.FindProperty("showConditions");
            CreateShowConditionList();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox(
                "Gameplay uses the stable Placement Key. The concrete ad " +
                "asset type owns Provider and Ad Format identity.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(
                    _placementKey,
                    new GUIContent(
                        "Placement Key",
                        "Stable gameplay identity. This is not a provider Ad Unit ID."));
                DrawAdIdentity();
                EditorGUILayout.PropertyField(
                    _autoPreload,
                    new GUIContent(
                        "Auto Preload",
                        "Begin loading this placement after Advertising initializes."));

                if (((AdvertisingPlacementAsset)target).Behavior !=
                    AdvertisingBehavior.Display)
                {
                    DrawFullScreenPolicy();
                }

                DrawShowConditions();

                DrawPropertiesExcluding(
                    serializedObject,
                    "m_Script",
                    "placementKey",
                    "formatKey",
                    "behavior",
                    "autoPreload",
                    "minimumIntervalSeconds",
                    "maxShowsPerSession",
                    "showConditions");
            }

            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);

            if (EditorUiLayout.PrimaryButton("Validate Placement"))
            {
                ValidatePlacement();
            }
        }

        private void CreateShowConditionList()
        {
            if (_showConditions == null || targets.Length != 1)
            {
                _showConditionList = null;
                return;
            }

            _showConditionList = new ReorderableList(
                serializedObject,
                _showConditions,
                true,
                true,
                true,
                true);
            _showConditionList.drawHeaderCallback =
                rect => EditorGUI.LabelField(
                    rect,
                    new GUIContent(
                        "Show Conditions (All Required)",
                        "Every listed condition must allow presentation. Conditions do not block preload."));
            _showConditionList.elementHeightCallback = index =>
                EditorGUIUtility.singleLineHeight + 6f;
            _showConditionList.drawElementCallback =
                (rect, index, active, focused) =>
                {
                    if (index < 0 || index >= _showConditions.arraySize)
                    {
                        return;
                    }

                    SerializedProperty element =
                        _showConditions.GetArrayElementAtIndex(index);
                    rect.y += 2f;
                    rect.height = EditorGUIUtility.singleLineHeight;
                    EditorGUI.ObjectField(
                        rect,
                        element,
                        typeof(UnityAdvertisingShowCondition),
                        GUIContent.none);
                };
            _showConditionList.onAddCallback = list =>
            {
                serializedObject.Update();
                int index = _showConditions.arraySize;
                _showConditions.arraySize++;
                _showConditions.GetArrayElementAtIndex(index)
                    .objectReferenceValue = null;
                serializedObject.ApplyModifiedProperties();
                list.index = index;
            };
            _showConditionList.onRemoveCallback = list =>
            {
                Undo.RecordObject(target, "Remove Advertising Show Condition");
                ReorderableList.defaultBehaviours.DoRemoveButton(list);
                serializedObject.ApplyModifiedProperties();
            };
        }

        private void DrawShowConditions()
        {
            EditorGUILayout.Space(5f);

            if (targets.Length != 1)
            {
                EditorGUILayout.HelpBox(
                    "Select one Advertising Placement to edit Show Conditions.",
                    MessageType.Info);
                return;
            }

            _showConditionList?.DoLayoutList();

            if (EditorUiLayout.CompactButton(
                    "Create Condition Asset...",
                    160f))
            {
                ShowCreateConditionMenu();
            }

            if (_showConditions != null && _showConditions.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "No Show Conditions: this placement uses global access, consent, readiness, cooldown, and session-limit rules only.",
                    MessageType.None);
            }
        }

        private void ShowCreateConditionMenu()
        {
            List<Type> types = GetConditionTypes();
            var menu = new GenericMenu();

            if (types.Count == 0)
            {
                menu.AddDisabledItem(
                    new GUIContent("No Show Condition types installed"));
            }

            for (int index = 0; index < types.Count; index++)
            {
                Type conditionType = types[index];
                menu.AddItem(
                    new GUIContent(GetConditionDisplayName(conditionType)),
                    false,
                    () => CreateConditionAsset(conditionType));
            }

            menu.ShowAsContext();
        }

        private void CreateConditionAsset(Type conditionType)
        {
            string displayName = GetConditionDisplayName(conditionType);
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Advertising Show Condition",
                $"New {displayName}",
                "asset",
                "Choose where to save the reusable Show Condition asset.");

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            var condition = ScriptableObject.CreateInstance(conditionType) as
                UnityAdvertisingShowCondition;

            if (condition == null)
            {
                throw new InvalidOperationException(
                    $"Show Condition type '{conditionType.FullName}' is not a ScriptableObject asset.");
            }

            condition.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(condition, path);
            Undo.RegisterCreatedObjectUndo(
                condition,
                "Create Advertising Show Condition");
            serializedObject.Update();
            Undo.RecordObject(target, "Assign Advertising Show Condition");
            int index = _showConditions.arraySize;
            _showConditions.arraySize++;
            SerializedProperty element =
                _showConditions.GetArrayElementAtIndex(index);
            element.objectReferenceValue = condition;
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            _showConditionList.index = index;
            EditorGUIUtility.PingObject(condition);
        }

        private static List<Type> GetConditionTypes()
        {
            var result = new List<Type>();

            foreach (Type type in
                     TypeCache.GetTypesDerivedFrom<
                         UnityAdvertisingShowCondition>())
            {
                if (!type.IsAbstract &&
                    !type.ContainsGenericParameters)
                {
                    result.Add(type);
                }
            }

            result.Sort(
                (left, right) => string.Compare(
                    GetConditionDisplayName(left),
                    GetConditionDisplayName(right),
                    StringComparison.Ordinal));
            return result;
        }

        private static string GetConditionDisplayName(Type type)
        {
            string name = type.Name;

            if (name.EndsWith(
                    "AdvertisingShowCondition",
                    StringComparison.Ordinal))
            {
                name = name.Substring(
                    0,
                    name.Length - "AdvertisingShowCondition".Length);
            }
            else if (name.EndsWith("Condition", StringComparison.Ordinal))
            {
                name = name.Substring(
                    0,
                    name.Length - "Condition".Length);
            }

            return ObjectNames.NicifyVariableName(name);
        }

        private void DrawFullScreenPolicy()
        {
            EditorGUILayout.PropertyField(
                _minimumIntervalSeconds,
                new GUIContent(
                    "Minimum Interval (s)",
                    "Cooldown after a successful show. Zero disables the cooldown."));

            bool limited = _maxShowsPerSession.intValue > 0;
            bool nextLimited = EditorGUILayout.Toggle(
                new GUIContent(
                    "Limit Shows Per Session",
                    "Disabled stores zero, which means Unlimited."),
                limited);

            if (nextLimited != limited)
            {
                _maxShowsPerSession.intValue = nextLimited
                    ? Mathf.Max(1, _maxShowsPerSession.intValue)
                    : 0;
            }

            if (nextLimited)
            {
                _maxShowsPerSession.intValue = Mathf.Max(
                    1,
                    EditorGUILayout.IntField(
                        "Maximum Shows",
                        Mathf.Max(1, _maxShowsPerSession.intValue)));
            }
        }

        private void DrawAdIdentity()
        {
            if (targets.Length != 1)
            {
                EditorGUILayout.HelpBox(
                    "Select one Advertising Placement to inspect its ad identity.",
                    MessageType.Info);
                return;
            }

            var placement = (AdvertisingPlacementAsset)target;
            AdvertisingProviderAdAttribute providerAd =
                AdvertisingAdMetadata.GetProviderAd(placement.GetType());
            AdvertisingFormatAttribute format =
                AdvertisingAdMetadata.GetFormat(placement.GetType());

            if (providerAd == null || format == null)
            {
                EditorGUILayout.HelpBox(
                    "Legacy Placement: this asset stores Format and Behavior " +
                    "directly. New placements should be created from " +
                    "Advertising Manager as a provider-specific ad type.",
                    MessageType.Warning);
                DrawReadOnly("Provider", "Legacy / Binding-owned");
                DrawReadOnly("Ad Format", placement.FormatKey);
                DrawReadOnly("Behavior", placement.Behavior.ToString());
                return;
            }

            AdvertisingProviderAttribute provider =
                AdvertisingAdMetadata.GetProvider(providerAd.ProviderType);
            AdvertisingCatalogEditorUtility.PlacementOwner owner =
                AdvertisingCatalogEditorUtility.FindPlacementOwner(placement);
            DrawReadOnly(
                "Provider",
                provider?.DisplayName ?? providerAd.ProviderType.Name);
            DrawReadOnly("Ad Format", format.DisplayName);
            DrawReadOnly("Behavior", format.Behavior.ToString());

            if (!owner.IsValid)
            {
                EditorGUILayout.HelpBox(owner.Error, MessageType.Error);
            }
            else if (owner.Provider.GetType() != providerAd.ProviderType)
            {
                EditorGUILayout.HelpBox(
                    $"This {format.DisplayName} asset belongs to " +
                    $"'{provider?.DisplayName ?? providerAd.ProviderType.Name}' " +
                    $"but is bound by '{owner.Provider.name}'.",
                    MessageType.Error);
            }
        }

        private static void DrawReadOnly(string label, string value)
        {
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField(label, value ?? string.Empty);
            }
        }

        private void ValidatePlacement()
        {
            var errors = new List<string>();

            for (int index = 0; index < targets.Length; index++)
            {
                try
                {
                    ((AdvertisingPlacementAsset)targets[index]).Validate();
                }
                catch (Exception exception)
                {
                    errors.Add(exception.Message);
                }
            }

            EditorUtility.DisplayDialog(
                "Advertising Placement Validation",
                errors.Count == 0
                    ? "Placement configuration is valid."
                    : string.Join("\n\n", errors),
                "OK");
        }
    }
}
