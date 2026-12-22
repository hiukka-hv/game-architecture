using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static class UINavigationPopupStandard
    {
        public const AdditionalCanvasShaderChannels TextChannels =
            AdditionalCanvasShaderChannels.TexCoord1 |
            AdditionalCanvasShaderChannels.Normal |
            AdditionalCanvasShaderChannels.Tangent;

        public static List<string> Check(string prefabPath)
        {
            var findings = new List<string>();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                findings.Add($"F39: no prefab at '{prefabPath}'.");
                return findings;
            }

            CheckRoot(prefab, findings);
            CheckView(prefab, findings);
            CheckAddress(prefabPath, prefab.name, findings);
            return findings;
        }

        private static void CheckRoot(GameObject prefab, List<string> findings)
        {
            UnityUINavigationPopup[] popups = prefab.GetComponents<UnityUINavigationPopup>();
            if (popups.Length != 1 || prefab.GetComponentsInChildren<UnityUINavigationPopup>(true).Length != 1)
            {
                findings.Add("F39: the root must hold exactly one UnityUINavigationPopup.");
                return;
            }

            Canvas canvas = prefab.GetComponent<Canvas>();
            if (canvas == null || !SavedOverrideSorting(canvas))
            {
                findings.Add("F39: the root Canvas must override sorting.");
            }
            else if ((canvas.additionalShaderChannels & TextChannels) != TextChannels)
            {
                findings.Add("F39: the root Canvas must enable the TexCoord1, Normal and Tangent shader channels.");
            }

            using var serialized = new SerializedObject(popups[0]);
            if (serialized.FindProperty("transition")?.objectReferenceValue == null)
            {
                findings.Add("F39: the popup has no transition; use UnityUIPopupNavigationTransition.");
            }
        }

        private static bool SavedOverrideSorting(Canvas canvas)
        {
            // Unity ignores the setter on a root canvas, so the saved value is what counts.
            using var serialized = new SerializedObject(canvas);
            return serialized.FindProperty("m_OverrideSorting").boolValue;
        }

        private static void CheckView(GameObject prefab, List<string> findings)
        {
            Transform view = prefab.transform.Find("View");
            CanvasGroup group = view == null ? null : view.GetComponent<CanvasGroup>();
            if (group == null)
            {
                findings.Add("F39: the popup needs a direct 'View' child with a CanvasGroup.");
                return;
            }

            if (!Mathf.Approximately(group.alpha, 1f) || !group.interactable || !group.blocksRaycasts)
            {
                findings.Add("F39: the View CanvasGroup must stay at Alpha 1, Interactable and Blocks Raycasts.");
            }
        }

        private static void CheckAddress(string prefabPath, string name, List<string> findings)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            AddressableAssetEntry entry = settings == null
                ? null
                : settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(prefabPath));
            if (entry == null)
            {
                findings.Add("D10: the popup prefab is not Addressable.");
            }
            else if (entry.address != name)
            {
                findings.Add($"D10: the address is '{entry.address}'; it must be the file name '{name}'.");
            }
        }
    }
}
