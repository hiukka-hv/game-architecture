using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    /// <summary>
    /// Writes each localized text's fallback value into its TMP text while the Editor is not playing, so scenes and
    /// prefabs show real copy instead of a placeholder. Runs on the main thread from delayCall, only for texts in an open
    /// scene or Prefab Mode and never in batch mode; a prefab instance is left to its prefab asset unless it overrides
    /// the key. Fallback values are cached per config change; when a saved config changes them, open texts refresh.
    /// </summary>
    [InitializeOnLoad]
    internal static class LocalizedTextPreview
    {
        private const string RefreshMenu = "Tools/Unity Architect/Localization/Refresh Text Previews";
        private const string KeyProperty = "localizationKey";

        private static readonly HashSet<UnityLocalizedText> Pending = new HashSet<UnityLocalizedText>();
        private static Dictionary<string, string> _fallbacks;
        private static LocalizationConfig _cachedConfig;
        private static int _cachedDirtyCount = -1;
        private static bool _isScheduled;

        static LocalizedTextPreview()
        {
            UnityLocalizedText.EditorPreviewRequested = Schedule;
            EditorApplication.projectChanged += RefreshOpenTextsWhenFallbacksChange;
        }

        /// <summary>Writes the fallback for the text's key into its TMP text when it differs.</summary>
        /// <returns>True when the text changed.</returns>
        internal static bool Apply(UnityLocalizedText text, Func<string, string> lookup)
        {
            if (text == null || text.Target == null || lookup == null ||
                string.IsNullOrWhiteSpace(text.LocalizationKey) || IsInheritedFromPrefab(text))
            {
                return false;
            }

            string value = lookup(text.LocalizationKey.Trim());
            TMP_Text target = text.Target;
            if (string.IsNullOrEmpty(value) || string.Equals(target.text, value, StringComparison.Ordinal))
            {
                return false;
            }

            target.text = value;
            EditorUtility.SetDirty(target);
            return true;
        }

        [MenuItem(RefreshMenu)]
        private static void RefreshPrefabs()
        {
            int changed = 0;
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                if (EditorUtility.DisplayCancelableProgressBar("Localized text previews", path,
                        (float)index / guids.Length))
                {
                    break;
                }

                changed += RefreshPrefab(path);
            }

            EditorUtility.ClearProgressBar();
            Debug.Log($"Localized text previews: {changed} text(s) updated in prefabs.");
        }

        private static int RefreshPrefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int changed = 0;
                foreach (UnityLocalizedText text in root.GetComponentsInChildren<UnityLocalizedText>(true))
                {
                    changed += Apply(text, FindFallback) ? 1 : 0;
                }

                if (changed > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }

                return changed;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void Schedule(UnityLocalizedText text)
        {
            Pending.Add(text);
            if (_isScheduled)
            {
                return;
            }

            _isScheduled = true;
            EditorApplication.delayCall += Flush;
        }

        private static void Flush()
        {
            _isScheduled = false;
            UnityLocalizedText[] texts = new UnityLocalizedText[Pending.Count];
            Pending.CopyTo(texts);
            Pending.Clear();
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode)
            {
                return;
            }

            foreach (UnityLocalizedText text in texts)
            {
                if (IsOpenForEditing(text))
                {
                    Apply(text, FindFallback);
                }
            }
        }

        private static string FindFallback(string key)
        {
            LocalizationConfig config = LocalizationConfigEditorUtility.GetActiveConfig();
            if (config == null)
            {
                return string.Empty;
            }

            int dirtyCount = EditorUtility.GetDirtyCount(config);
            if (_fallbacks == null || _cachedConfig != config || _cachedDirtyCount != dirtyCount)
            {
                _fallbacks = ReadFallbacks(config);
                _cachedConfig = config;
                _cachedDirtyCount = dirtyCount;
            }

            return _fallbacks.TryGetValue(key, out string value) ? value : string.Empty;
        }

        private static Dictionary<string, string> ReadFallbacks(LocalizationConfig config)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.Ordinal);
            LocalizationEditorDocument document = LocalizationConfigEditorUtility.ReadDocument(config);
            LocalizationEditorLocale locale = document.FindLocale(document.FallbackLocale);
            if (locale == null)
            {
                return result;
            }

            foreach (LocalizationEditorEntry entry in locale.Entries)
            {
                if (!string.IsNullOrEmpty(entry.Key))
                {
                    result[entry.Key] = entry.Value ?? string.Empty;
                }
            }

            return result;
        }

        private static void RefreshOpenTextsWhenFallbacksChange()
        {
            LocalizationConfig config = LocalizationConfigEditorUtility.GetActiveConfig();
            if (config == null || Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                _fallbacks = null;
                return;
            }

            Dictionary<string, string> previous = _fallbacks;
            _fallbacks = ReadFallbacks(config);
            _cachedConfig = config;
            _cachedDirtyCount = EditorUtility.GetDirtyCount(config);
            if (previous != null && HaveSameValues(previous, _fallbacks))
            {
                return;
            }

            foreach (UnityLocalizedText text in FindOpenTexts())
            {
                Schedule(text);
            }
        }

        internal static bool HaveSameValues(Dictionary<string, string> left, Dictionary<string, string> right)
        {
            if (left.Count != right.Count)
            {
                return false;
            }

            foreach (KeyValuePair<string, string> pair in left)
            {
                if (!right.TryGetValue(pair.Key, out string value) ||
                    !string.Equals(pair.Value, value, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static IEnumerable<UnityLocalizedText> FindOpenTexts()
        {
            foreach (UnityLocalizedText text in UnityEngine.Object.FindObjectsByType<UnityLocalizedText>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                yield return text;
            }

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null)
            {
                yield break;
            }

            foreach (UnityLocalizedText text in stage.prefabContentsRoot.GetComponentsInChildren<UnityLocalizedText>(true))
            {
                yield return text;
            }
        }

        private static bool IsOpenForEditing(UnityLocalizedText text)
        {
            if (text == null || !text.gameObject.scene.IsValid())
            {
                return false;
            }

            return !EditorSceneManager.IsPreviewScene(text.gameObject.scene) ||
                   PrefabStageUtility.GetPrefabStage(text.gameObject) != null;
        }

        private static bool IsInheritedFromPrefab(UnityLocalizedText text)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(text))
            {
                return false;
            }

            PropertyModification[] modifications = PrefabUtility.GetPropertyModifications(text);
            UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromSource(text);
            if (modifications == null)
            {
                return true;
            }

            foreach (PropertyModification modification in modifications)
            {
                if (modification.target == source && modification.propertyPath == KeyProperty)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
