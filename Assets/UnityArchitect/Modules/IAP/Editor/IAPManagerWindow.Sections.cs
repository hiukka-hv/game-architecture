using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    public sealed partial class IAPManagerWindow : EditorWindow
    {
        private void DrawConfiguration()
        {
            _serializedConfiguration.Update();

            SerializedProperty catalog =
                _serializedConfiguration.FindProperty("catalog");
            SerializedProperty processor =
                _serializedConfiguration.FindProperty("purchaseProcessor");
            SerializedProperty useVerification =
                _serializedConfiguration.FindProperty("useServerToServerVerification");
            SerializedProperty verification =
                _serializedConfiguration.FindProperty("serverVerification");

            if (_selectedTab != ManagerTab.Products)
            {
                DrawSetupSummary(catalog, processor, useVerification, verification);
            }

            switch (_selectedTab)
            {
                case ManagerTab.Fulfillment:
                    DrawFulfillmentSection(processor);
                    break;
                case ManagerTab.Verification:
                    DrawVerificationSection(useVerification, verification);
                    break;
                case ManagerTab.Settings:
                    DrawSettingsSection();
                    break;
                default:
                    DrawProductsSection(catalog);
                    break;
            }

            if (_serializedConfiguration.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_configuration);
                RefreshValidation();
            }

            if (_selectedTab == ManagerTab.Products && _validationMessages.Count > 0)
            {
                _showProductValidation = EditorGUILayout.Foldout(_showProductValidation, "Configuration Issues", true);
                if (_showProductValidation)
                {
                    _validationScroll = EditorGUILayout.BeginScrollView(_validationScroll, GUILayout.MaxHeight(96f));
                    DrawValidationMessages();
                    EditorGUILayout.EndScrollView();
                }
            }
            else
            {
                DrawValidationMessages();
            }
        }

        private static void DrawSetupSummary(
            SerializedProperty catalog,
            SerializedProperty processor,
            SerializedProperty useVerification,
            SerializedProperty verification)
        {
            IAPCatalog catalogAsset =
                catalog.objectReferenceValue as IAPCatalog;
            int productCount = catalogAsset == null
                ? 0
                : catalogAsset.Entries.Count;
            bool verificationReady =
                !useVerification.boolValue ||
                verification.objectReferenceValue != null;

            bool compact =
                EditorGUIUtility.currentViewWidth < CompactLayoutThreshold;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(
                        catalogAsset == null
                            ? "Catalog: Missing"
                            : $"Products: {productCount}",
                        EditorStyles.miniBoldLabel);
                    if (!compact)
                    {
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(
                            processor.objectReferenceValue == null
                                ? "Fulfillment: Missing"
                                : "Fulfillment: Ready",
                            EditorStyles.miniLabel);
                        GUILayout.Space(12f);
                        GUILayout.Label(
                            useVerification.boolValue
                                ? verificationReady
                                    ? "Verification: Ready"
                                    : "Verification: Missing"
                                : "Verification: Off",
                            EditorStyles.miniLabel);
                    }
                }

                if (compact)
                {
                    GUILayout.Label(
                        processor.objectReferenceValue == null
                            ? "Fulfillment: Missing"
                            : "Fulfillment: Ready",
                        EditorStyles.miniLabel);
                    GUILayout.Label(
                        useVerification.boolValue
                            ? verificationReady
                                ? "Verification: Ready"
                                : "Verification: Missing"
                            : "Verification: Off",
                        EditorStyles.miniLabel);
                }
            }
        }

        private void DrawProductsSection(SerializedProperty catalog)
        {
            _productList.Bind(catalog.objectReferenceValue as IAPCatalog);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Product Catalog");

                if (EditorGUIUtility.currentViewWidth >=
                    CompactLayoutThreshold)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PropertyField(catalog, CatalogContent);
                        DrawSelectCatalogButton(catalog);
                    }
                }
                else
                {
                    EditorGUILayout.PropertyField(catalog, CatalogContent);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        DrawSelectCatalogButton(catalog);
                    }
                }

                if (catalog.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox(
                        "Assign a Catalog or create one before adding products.",
                        MessageType.Warning);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (EditorUiLayout.PrimaryButton(
                                "Create Catalog…",
                                tooltip:
                                    "Create and assign an IAP Catalog asset."))
                        {
                            CreateCatalog(catalog);
                        }
                    }
                }
                else if (_productList.Draw(catalog.objectReferenceValue as IAPCatalog))
                {
                    RefreshValidation();
                }
            }
        }

        private static void DrawSelectCatalogButton(SerializedProperty catalog)
        {
            if (catalog.objectReferenceValue == null ||
                !EditorUiLayout.CompactButton(
                    "Select",
                    tooltip: "Reveal the assigned IAP Catalog."))
            {
                return;
            }

            Selection.activeObject = catalog.objectReferenceValue;
            EditorGUIUtility.PingObject(catalog.objectReferenceValue);
        }

        private void DrawFulfillmentSection(SerializedProperty processor)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader(
                    "Purchase Fulfillment",
                    "The project processor grants and persists each order " +
                    "idempotently before returning Fulfilled.");
                EditorGUILayout.PropertyField(processor, ProcessorFactoryContent);

                if (processor.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox(
                        "Required. Select a project factory that creates the " +
                        "fulfillment processor with its runtime services, or " +
                        "generate an editable fail-closed script. Replace " +
                        "Deferred only after the game persists the grant " +
                        "idempotently.",
                        MessageType.Warning);
                }

                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    string buttonLabel =
                        processor.objectReferenceValue == null
                            ? "Set Up Processor…"
                            : "Change Processor…";

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (EditorUiLayout.PrimaryButton(
                                buttonLabel,
                                tooltip:
                                    "Select an existing purchase processor " +
                                    "factory or generate a project-owned " +
                                    "implementation."))
                        {
                            IAPImplementationAssetCreator.ShowProcessorMenu(_configuration, "purchaseProcessor");
                        }
                    }
                }
            }
        }

        private void DrawVerificationSection(SerializedProperty useVerification, SerializedProperty verification)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader(
                    "Server Verification",
                    "Real store proof must verify before fulfillment.");
                EditorGUILayout.PropertyField(useVerification, UseVerificationContent);

                if (!useVerification.boolValue)
                {
                    EditorGUILayout.HelpBox(
                        "Disabled. Enable only after a project backend can " +
                        "verify real store proof. The Editor purchase " +
                        "simulator is verified locally and never calls the " +
                        "backend.",
                        MessageType.Info);
                    return;
                }

                EditorGUILayout.PropertyField(verification, VerificationFactoryContent);

                if (verification.objectReferenceValue == null)
                {
                    EditorGUILayout.HelpBox(
                        "Verification is enabled but no runtime backend " +
                        "adapter is assigned. Purchases must remain blocked.",
                        MessageType.Error);
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "Player flow: store proof -> backend verifier -> " +
                        "project fulfillment -> store confirmation. Invalid " +
                        "credentials or network failures remain Deferred: " +
                        "the entitlement is not granted and the store order " +
                        "is not confirmed. Editor simulator orders bypass " +
                        "only the backend verification step.",
                        MessageType.Info);
                }

                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    string buttonLabel =
                        verification.objectReferenceValue == null
                            ? "Set Up Verification…"
                            : "Change Verification…";

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (EditorUiLayout.PrimaryButton(
                                buttonLabel,
                                tooltip:
                                    "Select an existing server verifier " +
                                    "factory or generate a project-owned " +
                                    "implementation."))
                        {
                            IAPImplementationAssetCreator
                                .ShowVerificationMenu(_configuration, "serverVerification");
                        }
                    }
                }
            }
        }

        private void DrawSettingsSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Store Settings", "Timeouts and the active store surface.");
                EditorGUILayout.HelpBox(
                    "Editor purchases use the Unity Architect Purchase " +
                    "Simulator. Player builds use the platform store.",
                    MessageType.Info);
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty( "initializationTimeoutSeconds"));
                EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty( "callbackTimeoutSeconds"));
                SerializedProperty enablePurchaseWait = _serializedConfiguration.FindProperty("enablePurchaseWaitTimeout");
                EditorGUILayout.PropertyField(enablePurchaseWait);
                using (new EditorGUI.DisabledScope(!enablePurchaseWait.boolValue))
                {
                    EditorGUILayout.PropertyField(_serializedConfiguration.FindProperty("purchaseWaitTimeoutSeconds"));
                }
            }
        }

        private void DrawValidationMessages()
        {
            if (_validationMessages.Count == 0)
            {
                return;
            }

            EditorGUILayout.Space(6f);
            for (int index = 0;
                 index < _validationMessages.Count;
                 index++)
            {
                EditorGUILayout.HelpBox(_validationMessages[index], MessageType.Error);
            }
        }

        private void DrawFooter()
        {
            string status = _validationMessages.Count == 0
                ? "IAP configuration is valid."
                : $"{_validationMessages.Count} validation issue(s).";
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUILayout.LabelField(status, EditorUiStyles.Status, FooterStatusOptions);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Validate", EditorStyles.toolbarButton, FooterActionOptions))
                {
                    RefreshValidation();
                }
            }
        }
    }
}
