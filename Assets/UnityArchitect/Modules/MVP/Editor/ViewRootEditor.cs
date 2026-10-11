using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.MVP.Editor
{
    [CustomEditor(typeof(ViewRoot))]
    public sealed class ViewRootEditor : UnityEditor.Editor
    {
        private const int MaximumInlineMessages = 6;

        private SerializedProperty _binders;

        private void OnEnable()
        {
            _binders = serializedObject.FindProperty("binders");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorUiLayout.DrawSectionHeader("Presenter Binders");
            EditorGUILayout.HelpBox(
                "The ViewRoot owns these presenters in authoring order. " +
                "Initialization follows this list; deactivation and disposal " +
                "run in reverse order.",
                MessageType.Info);

            using (EditorUiProperty.AuthoringBusyScope())
            {
                EditorGUILayout.PropertyField(_binders, includeChildren: true);
            }

            if (!IsAuthoringBusy())
            {
                serializedObject.ApplyModifiedProperties();
            }

            ViewRoot viewRoot = (ViewRoot)target;
            List<ValidationMessage> messages =
                Validate(viewRoot, _binders);

            DrawValidation(messages);

            EditorGUILayout.Space(6f);
            EditorUiLayout.DrawSectionHeader("View Root Actions");

            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Collect Binders From Hierarchy",
                EditorUiStyles.PrimaryButton);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Validate View Root",
                EditorUiStyles.CompactButton,
                124f);

            using (EditorUiProperty.AuthoringBusyScope())
            {
                if (EditorUiLayout.PrimaryButton(
                        "Collect Binders From Hierarchy",
                        actionWidth))
                {
                    CollectBinders(viewRoot);
                }
            }

            if (EditorUiLayout.CompactButton(
                    "Validate View Root",
                    actionWidth))
            {
                ShowValidationDialog(viewRoot, messages);
            }
        }

        private void CollectBinders(ViewRoot viewRoot)
        {
            if (viewRoot == null || IsAuthoringBusy())
            {
                return;
            }

            List<PresenterBinder> collected =
                new List<PresenterBinder>();

            CollectOwnedBinders(
                viewRoot.transform,
                viewRoot,
                collected);

            Undo.RecordObject(
                viewRoot,
                "Collect MVP Presenter Binders");

            serializedObject.Update();
            _binders.arraySize = collected.Count;

            for (int index = 0;
                 index < collected.Count;
                 index++)
            {
                _binders
                    .GetArrayElementAtIndex(index)
                    .objectReferenceValue = collected[index];
            }

            serializedObject.ApplyModifiedProperties();
            PrefabUtility.RecordPrefabInstancePropertyModifications(
                viewRoot);
            EditorUtility.SetDirty(viewRoot);
        }

        private static bool IsAuthoringBusy() => !CanAuthor(
            EditorApplication.isPlayingOrWillChangePlaymode,
            EditorApplication.isCompiling,
            EditorApplication.isUpdating);

        private static bool CanAuthor(bool isPlaying, bool isCompiling, bool isUpdating) =>
            !isPlaying && !isCompiling && !isUpdating;

        private static void CollectOwnedBinders(
            Transform current,
            ViewRoot owner,
            ICollection<PresenterBinder> result)
        {
            if (current != owner.transform &&
                current.TryGetComponent<ViewRoot>(out _))
            {
                return;
            }

            PresenterBinder[] localBinders =
                current.GetComponents<PresenterBinder>();

            for (int index = 0;
                 index < localBinders.Length;
                 index++)
            {
                result.Add(localBinders[index]);
            }

            for (int index = 0;
                 index < current.childCount;
                 index++)
            {
                CollectOwnedBinders(
                    current.GetChild(index),
                    owner,
                    result);
            }
        }

        private static List<ValidationMessage> Validate(
            ViewRoot viewRoot,
            SerializedProperty binders)
        {
            List<ValidationMessage> messages =
                new List<ValidationMessage>();
            HashSet<PresenterBinder> assigned =
                new HashSet<PresenterBinder>();

            for (int index = 0;
                 index < binders.arraySize;
                 index++)
            {
                PresenterBinder binder =
                    binders
                        .GetArrayElementAtIndex(index)
                        .objectReferenceValue as PresenterBinder;

                if (binder == null)
                {
                    messages.Add(
                        ValidationMessage.Error(
                            $"Binder element {index} is null."));
                    continue;
                }

                if (!assigned.Add(binder))
                {
                    messages.Add(
                        ValidationMessage.Error(
                            $"Binder '{binder.name}' is assigned more " +
                            "than once."));
                }

                ViewRoot actualOwner =
                    FindOwningViewRoot(binder.transform);

                if (actualOwner != viewRoot)
                {
                    messages.Add(
                        ValidationMessage.Error(
                            $"Binder '{binder.name}' belongs to " +
                            $"ViewRoot '{GetObjectName(actualOwner)}', not " +
                            $"'{viewRoot.name}'."));
                }
            }

            List<PresenterBinder> discovered =
                new List<PresenterBinder>();
            CollectOwnedBinders(
                viewRoot.transform,
                viewRoot,
                discovered);

            for (int index = 0;
                 index < discovered.Count;
                 index++)
            {
                PresenterBinder binder = discovered[index];

                if (!assigned.Contains(binder))
                {
                    messages.Add(
                        ValidationMessage.Warning(
                            $"Binder '{binder.name}' is owned by this root " +
                            "but is not registered."));
                }
            }

            return messages;
        }

        private static ViewRoot FindOwningViewRoot(
            Transform current)
        {
            while (current != null)
            {
                if (current.TryGetComponent(
                        out ViewRoot viewRoot))
                {
                    return viewRoot;
                }

                current = current.parent;
            }

            return null;
        }

        private static string GetObjectName(
            Object value)
        {
            return value == null
                ? "none"
                : value.name;
        }

        private static void DrawValidation(
            IReadOnlyList<ValidationMessage> messages)
        {
            if (messages.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "ViewRoot configuration is valid.",
                    MessageType.Info);
                return;
            }

            int visibleCount = Mathf.Min(
                messages.Count,
                MaximumInlineMessages);

            for (int index = 0;
                 index < visibleCount;
                 index++)
            {
                EditorGUILayout.HelpBox(
                    messages[index].Message,
                    messages[index].Type);
            }

            if (messages.Count > visibleCount)
            {
                EditorGUILayout.HelpBox(
                    $"{messages.Count - visibleCount} additional issue(s). " +
                    "Use Validate View Root to inspect the full report.",
                    MessageType.Warning);
            }
        }

        private static void ShowValidationDialog(
            ViewRoot viewRoot,
            IReadOnlyList<ValidationMessage> messages)
        {
            if (messages.Count == 0)
            {
                EditorUtility.DisplayDialog(
                    "MVP ViewRoot Validation",
                    $"ViewRoot '{viewRoot.name}' is valid.",
                    "OK");
                return;
            }

            System.Text.StringBuilder report =
                new System.Text.StringBuilder();

            for (int index = 0;
                 index < messages.Count;
                 index++)
            {
                if (index > 0)
                {
                    report.AppendLine();
                    report.AppendLine();
                }

                report.Append(
                    messages[index].Type == MessageType.Error
                        ? "Error: "
                        : "Warning: ");
                report.Append(messages[index].Message);
            }

            EditorUtility.DisplayDialog(
                "MVP ViewRoot Validation",
                report.ToString(),
                "OK");
        }

        private readonly struct ValidationMessage
        {
            public string Message { get; }

            public MessageType Type { get; }

            private ValidationMessage(
                string message,
                MessageType type)
            {
                Message = message;
                Type = type;
            }

            public static ValidationMessage Error(
                string message)
            {
                return new ValidationMessage(
                    message,
                    MessageType.Error);
            }

            public static ValidationMessage Warning(
                string message)
            {
                return new ValidationMessage(
                    message,
                    MessageType.Warning);
            }
        }
    }
}
