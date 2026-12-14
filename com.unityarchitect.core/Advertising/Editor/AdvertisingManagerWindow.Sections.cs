using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Editor.PackageManagement;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    public sealed partial class AdvertisingManagerWindow : EditorWindow
    {
        private void DrawConsentHealth()
        {
            if (!_configuration.ConsentEnabled)
            {
                EditorUiPage.Hint(
                    "Ads consent is disabled. Advertising uses a NotRequired no-op consent service.");
                return;
            }

            UnityAdvertisingProviderFactoryAsset primary =
                _configuration.PrimaryConsentProvider;

            if (primary == null)
            {
                EditorGUILayout.HelpBox(
                    "Select one Primary Consent Provider before running on a device.",
                    MessageType.Error);
                return;
            }

            bool registered = false;

            if (_configuration.Catalog != null)
            {
                for (int index = 0;
                     index < _configuration.Catalog.Providers.Count;
                     index++)
                {
                    if (ReferenceEquals(_configuration.Catalog.Providers[index], primary))
                    {
                        registered = true;
                        break;
                    }
                }
            }

            if (!registered || !primary.SupportsAdvertisingConsent)
            {
                EditorGUILayout.HelpBox(
                    !registered
                        ? "Primary Consent Provider must be registered in the selected Advertising Catalog."
                        : $"Provider '{primary.name}' does not implement Advertising consent.",
                    MessageType.Error);
            }
        }

        private void DrawCatalogActions()
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (_configuration == null &&
                    EditorUiLayout.CompactButton(
                        "Config",
                        EditorUiMetrics.StandardActionWidth,
                        "Create an Advertising Configuration asset."))
                {
                    CreateConfiguration();
                }

                if (_catalog == null && EditorUiLayout.CompactButton(
                        "Catalog",
                        EditorUiMetrics.StandardActionWidth,
                        "Create an Advertising Catalog asset."))
                {
                    CreateCatalog();
                }

                using (new EditorGUI.DisabledScope(_catalog == null))
                {
                    if (EditorUiLayout.CompactButton(
                            "Provider",
                            EditorUiMetrics.StandardActionWidth,
                            "Create an Advertising provider asset."))
                    {
                        ShowAddProviderMenu(GUILayoutUtility.GetLastRect());
                    }
                }

                GUILayout.FlexibleSpace();

                if (EditorUiLayout.CompactButton(
                        "SDK Setup",
                        EditorUiMetrics.StandardActionWidth,
                        "Open package and provider SDK setup."))
                {
                    UnityArchitectPackageSetupWindow.Open();
                }
            }

            if (_catalog == null)
            {
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorUiStyles.Row))
            {
                _providerToAdd =
                    (UnityAdvertisingProviderFactoryAsset)
                    EditorGUILayout.ObjectField(
                        new GUIContent(
                            "Add Existing Provider",
                            "Drag a provider asset here. Its existing placement bindings are adopted into this catalog in one validated operation."),
                        _providerToAdd,
                        typeof(UnityAdvertisingProviderFactoryAsset),
                        false);

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           _providerToAdd == null))
                {
                    if (EditorUiLayout.CompactButton("Add"))
                    {
                        AddExistingProvider();
                    }
                }
            }
        }

        private UnityAdvertisingProviderFactoryAsset DrawProviderSelector()
        {
            int count = _catalog.Providers.Count;
            _providerIndex = Mathf.Clamp(_providerIndex, 0, count - 1);
            var names = new string[count];

            for (int index = 0; index < count; index++)
            {
                UnityAdvertisingProviderFactoryAsset candidate =
                    _catalog.Providers[index];
                AdvertisingProviderAttribute metadata =
                    AdvertisingAdMetadata.GetProvider(candidate?.GetType());
                names[index] = candidate == null
                    ? "Missing Provider"
                    : $"{metadata?.DisplayName ?? candidate.GetType().Name} — {candidate.name}";
            }

            _providerIndex = EditorGUILayout.Popup("Provider", _providerIndex, names);
            UnityAdvertisingProviderFactoryAsset provider =
                _catalog.Providers[_providerIndex];

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(
                        "Selected Provider",
                        provider,
                        provider == null
                            ? typeof(UnityAdvertisingProviderFactoryAsset)
                            : provider.GetType(),
                        false);
                }

                using (new EditorGUI.DisabledScope(provider == null))
                {
                    if (EditorUiLayout.CompactButton("Select"))
                    {
                        Selection.activeObject = provider;
                    }
                }
            }

            return provider;
        }

        private void DrawAdTypes(UnityAdvertisingProviderFactoryAsset provider, bool canCreate)
        {
            using (EditorUiPage.Card("Ad Types"))
            {
                AdvertisingCatalogEditorUtility.AdTypeOption[] options =
                    AdvertisingCatalogEditorUtility.GetAdTypeOptions(provider);

                if (options.Length == 0)
                {
                    EditorGUILayout.HelpBox(
                        "This provider package does not contain any valid concrete ad types.",
                        MessageType.Error);
                    return;
                }

                for (int index = 0; index < options.Length; index++)
                {
                    AdvertisingCatalogEditorUtility.AdTypeOption option =
                        options[index];
                    int count =
                        AdvertisingCatalogEditorUtility.CountBindingsOfType(provider, option.Type);

                    using (new EditorGUILayout.HorizontalScope(EditorUiStyles.Row))
                    {
                        EditorGUILayout.LabelField(
                            new GUIContent(option.Format.DisplayName, option.Type.FullName),
                            GUILayout.MinWidth(120f));
                        GUILayout.Label(
                            count == 1
                                ? "1 placement"
                                : $"{count} placements",
                            EditorStyles.miniLabel,
                            GUILayout.Width(82f));

                        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || !canCreate))
                        {
                            if (EditorUiLayout.CompactButton(
                                    "Create",
                                    EditorUiMetrics.CompactActionWidth,
                                    "Create a placement of this ad type."))
                            {
                                EditorUiLayout.ShowCenteredPopup(
                                    new AdvertisingPlacementCreatePopup(_catalog, provider, option.Type),
                                    position.size);
                            }
                        }
                    }
                }
            }
        }

        private bool DrawCreationHealth()
        {
            List<string> errors = GetCreationErrors();

            if (errors.Count == 0)
            {
                return true;
            }

            EditorGUILayout.HelpBox(
                "Create is blocked until invalid provider bindings are repaired.\n\n" +
                string.Join("\n", errors),
                MessageType.Error);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (EditorUiLayout.PrimaryButton("Repair Invalid Bindings"))
                {
                    int removed =
                        AdvertisingCatalogEditorUtility.RepairInvalidBindings(_catalog);
                    EditorUtility.DisplayDialog(
                        "Repair Advertising Bindings",
                        removed > 0
                            ? $"Removed {removed} invalid provider binding(s)."
                            : "No repairable binding was found. Fix missing provider references in the Catalog Inspector.",
                        "OK");
                    InvalidateCreationHealth();
                    Repaint();
                }
            }

            return false;
        }

        private static bool DrawBindings(UnityAdvertisingProviderFactoryAsset provider)
        {
            using (EditorUiPage.Card("Provider Bindings"))
            {
                var serialized = new SerializedObject(provider);
                serialized.Update();

                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    EditorGUILayout.PropertyField(serialized.FindProperty("bindings"), new GUIContent("Placements"), true);
                }

                return serialized.ApplyModifiedProperties();
            }
        }

        private static void DrawShowConditions(UnityAdvertisingProviderFactoryAsset provider)
        {
            using (EditorUiPage.Card("Placement Show Conditions"))
            {
                EditorGUILayout.LabelField("Conditions are reusable assets evaluated only when " +
                "presenting an ad. Select a placement to assign, create, " +
                "remove, or reorder its condition assets.", EditorUiStyles.Subtitle);
                if (provider.Bindings.Count == 0)
                {
                    EditorGUILayout.LabelField("No placements are bound to this provider.", EditorStyles.miniLabel);
                    return;
                }

                for (int index = 0; index < provider.Bindings.Count; index++)
                {
                    AdvertisingPlacementAsset placement =
                        provider.Bindings[index]?.Placement;

                    if (placement == null)
                    {
                        continue;
                    }

                    using (new EditorGUILayout.HorizontalScope(EditorUiStyles.Row))
                    {
                        EditorGUILayout.ObjectField(placement, placement.GetType(), false);
                        int count = placement.ShowConditions.Count;
                        GUILayout.Label(
                            count == 1
                                ? "1 condition"
                                : $"{count} conditions",
                            EditorStyles.miniLabel,
                            GUILayout.Width(82f));

                        if (EditorUiLayout.CompactButton("Edit"))
                        {
                            Selection.activeObject = placement;
                            EditorGUIUtility.PingObject(placement);
                        }
                    }
                }
            }
        }

        private void DrawValidation()
        {
            using (EditorUiPage.Card("Validation"))
            {
                if (!EditorUiLayout.PrimaryButton("Validate Catalog"))
                {
                    return;
                }

                AdvertisingCatalogEditorUtility.Invalidate();
                List<string> errors =
                    AdvertisingCatalogEditorUtility.ValidateCatalog(_catalog);
                EditorUtility.DisplayDialog(
                    "Advertising Catalog Validation",
                    errors.Count == 0
                        ? "Providers, concrete ad types, bindings, and platform Ad Unit IDs are valid."
                        : string.Join("\n\n", errors),
                    "OK");
            }
        }
    }
}
