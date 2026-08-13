using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    [CustomEditor(typeof(UnityLocalizationScope))]
    internal sealed class UnityLocalizationScopeEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            UnityLocalizationScope scope =
                (UnityLocalizationScope)target;
            UnityLocalizedText[] discovered =
                scope.GetComponentsInChildren<UnityLocalizedText>(true);
            int ownedCount = 0;
            for (int index = 0; index < discovered.Length; index++)
            {
                UnityLocalizedText binding = discovered[index];
                if (binding != null &&
                    ReferenceEquals(
                        binding.GetComponentInParent<
                            UnityLocalizationScope>(true),
                        scope))
                {
                    ownedCount++;
                }
            }

            EditorGUILayout.LabelField("Owned Localized Texts", ownedCount.ToString());
            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField(
                    "Runtime State",
                    scope.IsInitialized ? "Initialized" : "Waiting");
            }

            EditorGUILayout.HelpBox(
                "Register this component once with the lifecycle owner for " +
                "its Screen, Popup, or Scene scope. It resolves " +
                "ILocalizationService and updates the nearest localized " +
                "texts, including inactive children. Nested localization " +
                "scopes own their own children.",
                MessageType.Info);
        }
    }
}
