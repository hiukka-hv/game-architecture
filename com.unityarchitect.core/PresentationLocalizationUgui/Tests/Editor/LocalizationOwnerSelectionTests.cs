using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor.Tests
{
    public sealed class LocalizationOwnerSelectionTests
    {
        [Test]
        public void Summary_WhenConfigChanges_RefreshesOnceAndSupportsUndoRecovery()
        {
            LocalizationConfig config = ScriptableObject.CreateInstance<LocalizationConfig>();
            SetSummaryTables(config, "one");
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(config);
            try
            {
                InvokeSummary(editor, "RefreshSnapshot");
                object first = ReadSummary(editor);
                Assert.That(SummaryValue(first, "Coverage"), Is.EqualTo("1 locales · 1 keys"));
                for (int index = 0; index < 10; index++)
                {
                    InvokeSummary(editor, "CheckSourceVersion");
                    InvokeSummary(editor, "RefreshSnapshot");
                    Assert.That(ReadSummary(editor), Is.SameAs(first));
                }

                Undo.RegisterCompleteObjectUndo(config, "Change Test Localization");
                SetSummaryTables(config, "two", "three");
                EditorUtility.SetDirty(config);
                InvokeSummary(editor, "CheckSourceVersion");
                InvokeSummary(editor, "QueueRefresh");
                InvokeSummary(editor, "QueueRefresh");
                InvokeSummary(editor, "RefreshSnapshot");
                object changed = ReadSummary(editor);
                Assert.That(changed, Is.Not.SameAs(first));
                Assert.That(SummaryValue(changed, "Coverage"), Is.EqualTo("1 locales · 2 keys"));
                InvokeSummary(editor, "RefreshSnapshot");
                Assert.That(ReadSummary(editor), Is.SameAs(changed));

                Undo.PerformUndo();
                InvokeSummary(editor, "RefreshSnapshot");
                Assert.That(SummaryValue(ReadSummary(editor), "Coverage"), Is.EqualTo("1 locales · 1 keys"));

                JsonUtility.FromJsonOverwrite("{\"tables\":[]}", config);
                EditorUtility.SetDirty(config);
                InvokeSummary(editor, "CheckSourceVersion");
                InvokeSummary(editor, "RefreshSnapshot");
                Assert.That(SummaryValue(ReadSummary(editor), "Error"), Is.Not.Null.And.Not.Empty);
                SetSummaryTables(config, "repaired");
                EditorUtility.SetDirty(config);
                InvokeSummary(editor, "CheckSourceVersion");
                InvokeSummary(editor, "RefreshSnapshot");
                Assert.That(SummaryValue(ReadSummary(editor), "Error"), Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(editor);
                Undo.ClearUndo(config);
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Summary_WhenDisabled_CancelsPendingWorkAndCanReopen()
        {
            LocalizationConfig config = ScriptableObject.CreateInstance<LocalizationConfig>();
            SetSummaryTables(config, "one");
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(config);
            try
            {
                InvokeSummary(editor, "QueueRefresh");
                InvokeSummary(editor, "OnDisable");
                InvokeSummary(editor, "QueueRefresh");
                InvokeSummary(editor, "RefreshSnapshot");
                Assert.That(ReadSummary(editor), Is.Null);
                Assert.That(EditorApplication.delayCall == null ||
                    System.Array.TrueForAll(EditorApplication.delayCall.GetInvocationList(),
                        callback => !ReferenceEquals(callback.Target, editor)), Is.True);
                InvokeSummary(editor, "OnEnable");
                InvokeSummary(editor, "RefreshSnapshot");
                Assert.That(SummaryValue(ReadSummary(editor), "Coverage"), Is.EqualTo("1 locales · 1 keys"));
            }
            finally
            {
                Object.DestroyImmediate(editor);
                Object.DestroyImmediate(config);
            }
        }

        private static void SetSummaryTables(LocalizationConfig config, params string[] keys)
        {
            using (SerializedObject serialized = new SerializedObject(config))
            {
                SerializedProperty tables = serialized.FindProperty("tables");
                tables.arraySize = 1;
                SerializedProperty table = tables.GetArrayElementAtIndex(0);
                table.FindPropertyRelative("locale").stringValue = "en";
                SerializedProperty entries = table.FindPropertyRelative("entries");
                entries.arraySize = keys.Length;
                for (int index = 0; index < keys.Length; index++)
                {
                    SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                    entry.FindPropertyRelative("key").stringValue = keys[index];
                    entry.FindPropertyRelative("value").stringValue = keys[index];
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void InvokeSummary(UnityEditor.Editor editor, string method)
        {
            typeof(LocalizationConfigEditor).GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(editor, null);
        }

        private static object ReadSummary(UnityEditor.Editor editor)
        {
            return typeof(LocalizationConfigEditor).GetField("_summary",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(editor);
        }

        private static string SummaryValue(object summary, string property)
        {
            return (string)summary.GetType().GetProperty(property).GetValue(summary);
        }

        [Test]
        public void ActiveConfig_MissingOrClearedSelectionDoesNotFallback()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var type = typeof(LocalizationConfigEditorUtility);
            string key = (string)type.GetMethod("GetActiveConfigPreferenceKey", flags).Invoke(null, null);
            var invalidate = type.GetMethod("InvalidateConfigCache", flags);
            bool hadKey = EditorPrefs.HasKey(key);
            string previous = EditorPrefs.GetString(key, string.Empty);
            string firstPath = AssetDatabase.GenerateUniqueAssetPath("Assets/LocalizationOwnerFirst.asset");
            string secondPath = AssetDatabase.GenerateUniqueAssetPath("Assets/LocalizationOwnerSecond.asset");
            LocalizationConfig first = ScriptableObject.CreateInstance<LocalizationConfig>();
            LocalizationConfig second = ScriptableObject.CreateInstance<LocalizationConfig>();
            try
            {
                AssetDatabase.CreateAsset(first, firstPath);
                AssetDatabase.CreateAsset(second, secondPath);
                EditorPrefs.DeleteKey(key);
                invalidate.Invoke(null, null);
                Assert.That(LocalizationConfigEditorUtility.GetActiveConfig(), Is.Null);
                Assert.That(LocalizationConfigEditorUtility.FindFirstConfig(), Is.Null);
                LocalizationConfigEditorUtility.SetActiveConfig(first);
                invalidate.Invoke(null, null);
                Assert.That(LocalizationConfigEditorUtility.GetActiveConfig(), Is.SameAs(first));
                AssetDatabase.DeleteAsset(firstPath);
                invalidate.Invoke(null, null);
                Assert.That(LocalizationConfigEditorUtility.GetActiveConfig(), Is.Null);
                LocalizationConfigEditorUtility.SetActiveConfig(second);
                LocalizationConfigEditorUtility.SetActiveConfig(null);
                invalidate.Invoke(null, null);
                Assert.That(LocalizationConfigEditorUtility.GetActiveConfig(), Is.Null);
            }
            finally
            {
                if (hadKey) EditorPrefs.SetString(key, previous);
                else EditorPrefs.DeleteKey(key);
                AssetDatabase.DeleteAsset(firstPath);
                AssetDatabase.DeleteAsset(secondPath);
                invalidate.Invoke(null, null);
            }
        }
    }
}
