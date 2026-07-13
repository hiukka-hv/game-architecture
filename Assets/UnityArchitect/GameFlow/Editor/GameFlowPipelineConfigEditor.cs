using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.GameFlow.Editor
{
    [CustomEditor(typeof(GameFlowPipelineConfig))]
    public sealed class GameFlowPipelineConfigEditor :
        UnityEditor.Editor
    {
        private SerializedProperty _phases;

        private void OnEnable()
        {
            _phases =
                serializedObject.FindProperty("phases");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Phases run from top to bottom. Steps inside a phase run " +
                "sequentially or in parallel according to Execution Mode.",
                MessageType.Info);

            for (int phaseIndex = 0;
                 phaseIndex < _phases.arraySize;
                 phaseIndex++)
            {
                if (DrawPhase(phaseIndex))
                {
                    GUIUtility.ExitGUI();
                }

                EditorGUILayout.Space(4f);
            }

            if (GUILayout.Button("Add Phase"))
            {
                AddPhase();
            }

            serializedObject.ApplyModifiedProperties();
        }

        private bool DrawPhase(
            int phaseIndex)
        {
            SerializedProperty phase =
                _phases.GetArrayElementAtIndex(phaseIndex);

            SerializedProperty name =
                phase.FindPropertyRelative("name");

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            string label = string.IsNullOrWhiteSpace(name.stringValue)
                ? $"Phase {phaseIndex + 1}"
                : name.stringValue;

            phase.isExpanded =
                EditorGUILayout.Foldout(
                    phase.isExpanded,
                    label,
                    true);

            using (new EditorGUI.DisabledScope(phaseIndex == 0))
            {
                if (GUILayout.Button("▲", GUILayout.Width(28f)))
                {
                    _phases.MoveArrayElement(
                        phaseIndex,
                        phaseIndex - 1);

                    serializedObject.ApplyModifiedProperties();

                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }

            using (new EditorGUI.DisabledScope(
                       phaseIndex == _phases.arraySize - 1))
            {
                if (GUILayout.Button("▼", GUILayout.Width(28f)))
                {
                    _phases.MoveArrayElement(
                        phaseIndex,
                        phaseIndex + 1);

                    serializedObject.ApplyModifiedProperties();

                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }

            if (GUILayout.Button("×", GUILayout.Width(28f)))
            {
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                RemovePhase(phaseIndex);
                return true;
            }

            EditorGUILayout.EndHorizontal();

            if (!phase.isExpanded)
            {
                EditorGUILayout.EndVertical();
                return false;
            }

            EditorGUILayout.PropertyField(name);
            EditorGUILayout.PropertyField(
                phase.FindPropertyRelative("executionMode"));

            DrawScope(
                phaseIndex,
                phase.FindPropertyRelative("scope"));

            SerializedProperty steps =
                phase.FindPropertyRelative("steps");

            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField("Steps", EditorStyles.boldLabel);

            for (int stepIndex = 0;
                 stepIndex < steps.arraySize;
                 stepIndex++)
            {
                if (DrawStep(
                        phaseIndex,
                        steps,
                        stepIndex))
                {
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }

            if (GUILayout.Button("Add Step"))
            {
                ShowAddStepMenu(phaseIndex);
            }

            EditorGUILayout.EndVertical();
            return false;
        }

        private void DrawScope(
            int phaseIndex,
            SerializedProperty scopeProperty)
        {
            GameFlowPhaseScope scope =
                scopeProperty.objectReferenceValue as GameFlowPhaseScope;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(scopeProperty);

            if (GUILayout.Button(
                    scope == null ? "Add Scope" : "Change",
                    GUILayout.Width(82f)))
            {
                ShowScopeMenu(phaseIndex);
            }

            if (scope != null &&
                GUILayout.Button("×", GUILayout.Width(28f)))
            {
                RemoveScope(phaseIndex, scope);
                scope = null;
            }

            EditorGUILayout.EndHorizontal();

            if (scope != null)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                DrawInlineObject(scope);
                EditorGUILayout.EndVertical();
            }
        }

        private bool DrawStep(
            int phaseIndex,
            SerializedProperty steps,
            int stepIndex)
        {
            SerializedProperty stepProperty =
                steps.GetArrayElementAtIndex(stepIndex);

            GameFlowStep step =
                stepProperty.objectReferenceValue as GameFlowStep;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.PropertyField(
                stepProperty,
                new GUIContent($"{stepIndex + 1}"));

            using (new EditorGUI.DisabledScope(stepIndex == 0))
            {
                if (GUILayout.Button("▲", GUILayout.Width(28f)))
                {
                    steps.MoveArrayElement(stepIndex, stepIndex - 1);
                    serializedObject.ApplyModifiedProperties();
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }

            using (new EditorGUI.DisabledScope(
                       stepIndex == steps.arraySize - 1))
            {
                if (GUILayout.Button("▼", GUILayout.Width(28f)))
                {
                    steps.MoveArrayElement(stepIndex, stepIndex + 1);
                    serializedObject.ApplyModifiedProperties();
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }

            if (GUILayout.Button("×", GUILayout.Width(28f)))
            {
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                RemoveStep(phaseIndex, stepIndex, step);
                return true;
            }

            EditorGUILayout.EndHorizontal();

            if (step != null)
            {
                DrawInlineObject(step);
            }

            EditorGUILayout.EndVertical();
            return false;
        }

        private void AddPhase()
        {
            int index = _phases.arraySize;
            _phases.InsertArrayElementAtIndex(index);

            SerializedProperty phase =
                _phases.GetArrayElementAtIndex(index);

            phase.FindPropertyRelative("name").stringValue =
                $"New Phase {index + 1}";

            phase.FindPropertyRelative("executionMode").enumValueIndex =
                (int)GameFlowExecutionMode.Sequential;

            phase.FindPropertyRelative("steps").arraySize = 0;
            phase.isExpanded = true;
        }

        private void ShowAddStepMenu(
            int phaseIndex)
        {
            GenericMenu menu = new GenericMenu();
            bool hasItems = false;
            List<Type> stepTypes = new List<Type>();

            foreach (Type type in
                     TypeCache.GetTypesDerivedFrom<GameFlowStep>())
            {
                if (type.IsAbstract ||
                    type.IsGenericType ||
                    !typeof(ScriptableObject).IsAssignableFrom(type))
                {
                    continue;
                }

                stepTypes.Add(type);
            }

            stepTypes.Sort(
                (left, right) => string.Compare(
                    left.FullName,
                    right.FullName,
                    StringComparison.Ordinal));

            for (int index = 0;
                 index < stepTypes.Count;
                 index++)
            {
                Type type = stepTypes[index];
                hasItems = true;
                Type capturedType = type;

                menu.AddItem(
                    new GUIContent(ObjectNames.NicifyVariableName(type.Name)),
                    false,
                    () => AddStep(phaseIndex, capturedType));
            }

            if (!hasItems)
            {
                menu.AddDisabledItem(
                    new GUIContent("No GameFlowStep types found"));
            }

            menu.ShowAsContext();
        }

        private void ShowScopeMenu(
            int phaseIndex)
        {
            GenericMenu menu = new GenericMenu();
            List<Type> scopeTypes = new List<Type>();

            foreach (Type type in
                     TypeCache.GetTypesDerivedFrom<GameFlowPhaseScope>())
            {
                if (type.IsAbstract ||
                    type.IsGenericType ||
                    !typeof(ScriptableObject).IsAssignableFrom(type))
                {
                    continue;
                }

                scopeTypes.Add(type);
            }

            scopeTypes.Sort(
                (left, right) => string.Compare(
                    left.FullName,
                    right.FullName,
                    StringComparison.Ordinal));

            for (int index = 0;
                 index < scopeTypes.Count;
                 index++)
            {
                Type type = scopeTypes[index];
                Type capturedType = type;

                menu.AddItem(
                    new GUIContent(ObjectNames.NicifyVariableName(type.Name)),
                    false,
                    () => SetScope(phaseIndex, capturedType));
            }

            if (scopeTypes.Count == 0)
            {
                menu.AddDisabledItem(
                    new GUIContent("No GameFlowPhaseScope types found"));
            }

            menu.ShowAsContext();
        }

        private void AddStep(
            int phaseIndex,
            Type stepType)
        {
            serializedObject.Update();

            if (phaseIndex < 0 || phaseIndex >= _phases.arraySize)
            {
                return;
            }

            GameFlowStep step =
                (GameFlowStep)ScriptableObject.CreateInstance(stepType);

            step.name = CreateUniqueStepName(stepType);
            step.hideFlags = HideFlags.HideInHierarchy;

            Undo.RegisterCreatedObjectUndo(step, "Add Game Flow Step");
            AssetDatabase.AddObjectToAsset(step, target);

            SerializedProperty steps =
                _phases
                    .GetArrayElementAtIndex(phaseIndex)
                    .FindPropertyRelative("steps");

            int stepIndex = steps.arraySize;
            steps.InsertArrayElementAtIndex(stepIndex);
            steps.GetArrayElementAtIndex(stepIndex).objectReferenceValue = step;

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(target));
        }

        private string CreateUniqueStepName(
            Type stepType)
        {
            string baseName = stepType.Name.EndsWith(
                "GameFlowStep",
                StringComparison.Ordinal)
                ? stepType.Name.Substring(
                    0,
                    stepType.Name.Length - "GameFlowStep".Length) + "Step"
                : stepType.Name;

            UnityEngine.Object[] assets =
                AssetDatabase.LoadAllAssetsAtPath(
                    AssetDatabase.GetAssetPath(target));

            string[] names = new string[assets.Length];

            for (int index = 0;
                 index < assets.Length;
                 index++)
            {
                names[index] = assets[index].name;
            }

            return ObjectNames.GetUniqueName(names, baseName);
        }

        private void SetScope(
            int phaseIndex,
            Type scopeType)
        {
            serializedObject.Update();

            if (phaseIndex < 0 || phaseIndex >= _phases.arraySize)
            {
                return;
            }

            SerializedProperty property =
                _phases
                    .GetArrayElementAtIndex(phaseIndex)
                    .FindPropertyRelative("scope");

            GameFlowPhaseScope previous =
                property.objectReferenceValue as GameFlowPhaseScope;

            GameFlowPhaseScope scope =
                (GameFlowPhaseScope)ScriptableObject
                    .CreateInstance(scopeType);

            scope.name = CreateUniqueScopeName(scopeType);
            scope.hideFlags = HideFlags.HideInHierarchy;

            Undo.RegisterCreatedObjectUndo(scope, "Set Game Flow Scope");
            AssetDatabase.AddObjectToAsset(scope, target);

            property.objectReferenceValue = scope;
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(target));

            DestroyIfUnusedOwnedScope(previous);
        }

        private string CreateUniqueScopeName(
            Type scopeType)
        {
            string baseName = scopeType.Name.EndsWith(
                "GameFlowPhaseScope",
                StringComparison.Ordinal)
                ? scopeType.Name.Substring(
                    0,
                    scopeType.Name.Length -
                    "GameFlowPhaseScope".Length) + "PhaseScope"
                : scopeType.Name;

            UnityEngine.Object[] assets =
                AssetDatabase.LoadAllAssetsAtPath(
                    AssetDatabase.GetAssetPath(target));

            string[] names = new string[assets.Length];

            for (int index = 0;
                 index < assets.Length;
                 index++)
            {
                names[index] = assets[index].name;
            }

            return ObjectNames.GetUniqueName(names, baseName);
        }

        private void RemoveScope(
            int phaseIndex,
            GameFlowPhaseScope scope)
        {
            SerializedProperty property =
                _phases
                    .GetArrayElementAtIndex(phaseIndex)
                    .FindPropertyRelative("scope");

            property.objectReferenceValue = null;
            serializedObject.ApplyModifiedProperties();
            DestroyIfUnusedOwnedScope(scope);
        }

        private void RemoveStep(
            int phaseIndex,
            int stepIndex,
            GameFlowStep step)
        {
            SerializedProperty steps =
                _phases
                    .GetArrayElementAtIndex(phaseIndex)
                    .FindPropertyRelative("steps");

            SerializedProperty element =
                steps.GetArrayElementAtIndex(stepIndex);

            element.objectReferenceValue = null;
            steps.DeleteArrayElementAtIndex(stepIndex);
            serializedObject.ApplyModifiedProperties();

            DestroyIfUnusedOwnedStep(step);
        }

        private void RemovePhase(
            int phaseIndex)
        {
            SerializedProperty phase =
                _phases.GetArrayElementAtIndex(phaseIndex);

            SerializedProperty steps =
                phase.FindPropertyRelative("steps");

            GameFlowPhaseScope removedScope =
                phase.FindPropertyRelative("scope")
                    .objectReferenceValue as GameFlowPhaseScope;

            List<GameFlowStep> removedSteps =
                new List<GameFlowStep>(steps.arraySize);

            for (int index = 0;
                 index < steps.arraySize;
                 index++)
            {
                if (steps.GetArrayElementAtIndex(index)
                        .objectReferenceValue is GameFlowStep step)
                {
                    removedSteps.Add(step);
                }
            }

            _phases.DeleteArrayElementAtIndex(phaseIndex);
            serializedObject.ApplyModifiedProperties();

            for (int index = 0;
                 index < removedSteps.Count;
                 index++)
            {
                DestroyIfUnusedOwnedStep(removedSteps[index]);
            }

            DestroyIfUnusedOwnedScope(removedScope);
        }

        private void DestroyIfUnusedOwnedStep(
            GameFlowStep step)
        {
            if (step == null ||
                CountReferences(step) > 0 ||
                AssetDatabase.GetAssetPath(step) !=
                AssetDatabase.GetAssetPath(target))
            {
                return;
            }

            Undo.DestroyObjectImmediate(step);
            EditorUtility.SetDirty(target);
        }

        private void DestroyIfUnusedOwnedScope(
            GameFlowPhaseScope scope)
        {
            if (scope == null ||
                CountScopeReferences(scope) > 0 ||
                AssetDatabase.GetAssetPath(scope) !=
                AssetDatabase.GetAssetPath(target))
            {
                return;
            }

            Undo.DestroyObjectImmediate(scope);
            EditorUtility.SetDirty(target);
        }

        private int CountReferences(
            GameFlowStep step)
        {
            serializedObject.Update();
            int count = 0;

            for (int phaseIndex = 0;
                 phaseIndex < _phases.arraySize;
                 phaseIndex++)
            {
                SerializedProperty steps =
                    _phases
                        .GetArrayElementAtIndex(phaseIndex)
                        .FindPropertyRelative("steps");

                for (int stepIndex = 0;
                     stepIndex < steps.arraySize;
                     stepIndex++)
                {
                    if (steps.GetArrayElementAtIndex(stepIndex)
                            .objectReferenceValue == step)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private int CountScopeReferences(
            GameFlowPhaseScope scope)
        {
            serializedObject.Update();
            int count = 0;

            for (int phaseIndex = 0;
                 phaseIndex < _phases.arraySize;
                 phaseIndex++)
            {
                if (_phases
                        .GetArrayElementAtIndex(phaseIndex)
                        .FindPropertyRelative("scope")
                        .objectReferenceValue == scope)
                {
                    count++;
                }
            }

            return count;
        }

        private static void DrawInlineObject(
            UnityEngine.Object value)
        {
            SerializedObject child =
                new SerializedObject(value);

            child.Update();

            SerializedProperty iterator =
                child.GetIterator();

            bool enterChildren = true;

            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;

                if (iterator.propertyPath == "m_Script")
                {
                    continue;
                }

                EditorGUILayout.PropertyField(iterator, true);
            }

            if (child.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(value);
            }
        }
    }
}
