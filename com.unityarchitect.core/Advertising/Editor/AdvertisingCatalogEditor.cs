using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingCatalog))]
    public sealed class AdvertisingCatalogEditor : UnityEditor.Editor
    {
        private const float AddButtonWidth = 54f;
        private const float CreateButtonMinimumWidth = 128f;
        private const float ValidateButtonMinimumWidth = 112f;

        private SerializedProperty _placements;
        private SerializedProperty _providers;
        private UnityAdvertisingProviderFactoryAsset _providerToAdd;

        private void OnEnable()
        {
            _placements = serializedObject.FindProperty("placements");
            _providers = serializedObject.FindProperty("providers");
        }

        public override void OnInspectorGUI()
        {
            DrawRegistrations();
            DrawAddProvider();
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawActions((AdvertisingCatalog)target);
        }

        private void DrawRegistrations()
        {
            serializedObject.Update();
            EditorUiPage.Hint(
                "Concrete ad assets declare Provider and Ad Format identity. " +
                "Gameplay keeps stable Placement Keys; provider bindings " +
                "own platform Ad Unit IDs.");

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(_placements, new GUIContent("Registered Placements"), true);
                EditorGUILayout.PropertyField(_providers, new GUIContent("Registered Providers"), true);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawAddProvider()
        {
            EditorGUILayout.HelpBox(
                "Catalog routes are managed as a unit. Add an existing provider below " +
                "or use Advertising Manager to create providers and placements.",
                MessageType.None);

            using (EditorUiPage.Card("Catalog Actions"))
            {
                using (new EditorGUILayout.HorizontalScope(EditorUiStyles.Row))
                {
                    _providerToAdd = (UnityAdvertisingProviderFactoryAsset)EditorGUILayout.ObjectField(
                        new GUIContent(
                            "Add Existing Provider",
                            "Registers the provider and every placement already referenced by its bindings."),
                        _providerToAdd,
                        typeof(UnityAdvertisingProviderFactoryAsset),
                        false);

                    using (new EditorGUI.DisabledScope(
                               EditorApplication.isPlayingOrWillChangePlaymode || _providerToAdd == null))
                    {
                        if (EditorUiLayout.CompactButton("Add", AddButtonWidth))
                        {
                            AddExistingProvider();
                        }
                    }
                }
            }
        }

        private void DrawActions(AdvertisingCatalog catalog)
        {
            float actionWidth = MeasureActionWidth();

            if (EditorUiLayout.PrimaryButton("Open Advertising Manager", actionWidth))
            {
                AdvertisingManagerWindow.Open(catalog);
            }

            List<string> creationErrors = AdvertisingCatalogEditorUtility.GetCreationBlockingErrors(catalog);

            if (creationErrors.Count > 0)
            {
                DrawRepair(catalog, creationErrors, actionWidth);
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       catalog.Providers.Count == 0 ||
                       creationErrors.Count > 0))
            {
                if (EditorUiLayout.CompactButton(
                        "Create Placement...",
                        actionWidth,
                        "Create an Advertising placement."))
                {
                    EditorUiLayout.ShowCenteredPopup(new AdvertisingPlacementCreatePopup(catalog));
                }
            }

            if (catalog.Providers.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Assign a provider first. Use the Simulation provider to test without a vendor SDK.",
                    MessageType.Warning);
            }

            if (EditorUiLayout.CompactButton("Validate Catalog", actionWidth))
            {
                ValidateCatalog();
            }
        }

        private static float MeasureActionWidth()
        {
            float width = 0f;
            width = EditorUiLayout.AccumulateButtonGroupWidth(
                width,
                "Open Advertising Manager",
                EditorUiStyles.PrimaryButton);
            width = EditorUiLayout.AccumulateButtonGroupWidth(
                width,
                "Repair Invalid Bindings",
                EditorUiStyles.PrimaryButton);
            width = EditorUiLayout.AccumulateButtonGroupWidth(
                width,
                "Create Placement...",
                EditorUiStyles.CompactButton,
                CreateButtonMinimumWidth);
            return EditorUiLayout.AccumulateButtonGroupWidth(
                width,
                "Validate Catalog",
                EditorUiStyles.CompactButton,
                ValidateButtonMinimumWidth);
        }

        private static void DrawRepair(AdvertisingCatalog catalog, List<string> creationErrors, float actionWidth)
        {
            EditorGUILayout.HelpBox(
                "Create is blocked until invalid provider bindings are repaired.\n\n" +
                string.Join("\n", creationErrors),
                MessageType.Error);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!EditorUiLayout.PrimaryButton("Repair Invalid Bindings", actionWidth))
                {
                    return;
                }

                int removed = AdvertisingCatalogEditorUtility.RepairInvalidBindings(catalog);
                EditorUtility.DisplayDialog(
                    "Repair Advertising Bindings",
                    removed > 0
                        ? $"Removed {removed} invalid provider binding(s)."
                        : "No repairable binding was found. Fix missing provider references above.",
                    "OK");
            }
        }

        private void AddExistingProvider()
        {
            var catalog = (AdvertisingCatalog)target;

            if (!AdvertisingCatalogEditorUtility.TryAdoptExistingProvider(catalog, _providerToAdd, out string error))
            {
                EditorUtility.DisplayDialog("Add Existing Advertising Provider", error, "OK");
                return;
            }

            _providerToAdd = null;
            serializedObject.Update();
            Repaint();
        }

        private void ValidateCatalog()
        {
            AdvertisingCatalogEditorUtility.Invalidate();
            List<string> errors =
                AdvertisingCatalogEditorUtility.ValidateCatalog((AdvertisingCatalog)target);

            EditorUtility.DisplayDialog(
                "Advertising Catalog Validation",
                errors.Count == 0
                    ? "Placements, provider bindings, formats, and platform Ad Unit IDs are valid."
                    : string.Join("\n\n", errors),
                "OK");
        }
    }
}
