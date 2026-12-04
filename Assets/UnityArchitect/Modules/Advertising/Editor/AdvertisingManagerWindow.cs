using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Editor.PackageManagement;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    public sealed partial class AdvertisingManagerWindow : EditorWindow
    {
        [SerializeField]
        private AdvertisingConfiguration _configuration;
        [SerializeField]
        private bool _selectionInitialized;
        [SerializeField]
        private AdvertisingCatalog _catalog;
        private UnityAdvertisingProviderFactoryAsset _providerToAdd;
        private int _providerIndex;
        private Vector2 _scroll;
        private List<string> _creationErrors;
        private AdvertisingCatalog _creationHealthCatalog;

        [MenuItem("Tools/Unity Architect/Advertising/Manager")]
        public static void Open()
        {
            Open(null);
        }

        internal static void Open(AdvertisingCatalog catalog)
        {
            AdvertisingManagerWindow window =
                GetWindow<AdvertisingManagerWindow>("Advertising Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;

            if (catalog != null)
            {
                if (window._configuration != null && window._configuration.Catalog != catalog)
                {
                    window._configuration = null;
                }
                window._selectionInitialized = true;
                window._catalog = catalog;
                window._providerIndex = 0;
            }

            window.Show();
            window.Focus();
            window.Repaint();
        }

        private void OnEnable()
        {
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            EditorApplication.projectChanged += HandleProjectChanged;
            if (!_selectionInitialized)
            {
                _selectionInitialized = true;
                if (_configuration == null)
                {
                    _configuration = FindFirstAsset<AdvertisingConfiguration>();
                }
                _catalog = _configuration != null ? _configuration.Catalog : _catalog;
            }
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= HandleProjectChanged;
        }

        private void HandleProjectChanged()
        {
            InvalidateCreationHealth();
            Repaint();
        }

        private void OnGUI()
        {
            using (EditorUiPage.Page())
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
            EditorUiLayout.DrawPageHeader(
                "Advertising Manager",
                "Choose a provider, then create only the concrete ad types " +
                "implemented by that provider package.");
            EditorUiPage.Hint(
                "Editor Play Mode automatically presents every configured " +
                "production placement through the visual Simulator. Device " +
                "builds always use the configured MAX, AdMob, or other " +
                "production provider. Do not add a separate Simulation " +
                "provider to a production catalog.");

            using (EditorUiPage.Card("Configuration"))
            {
                EditorGUI.BeginChangeCheck();
                _configuration =
                    (AdvertisingConfiguration)EditorGUILayout.ObjectField(
                        "Configuration",
                        _configuration,
                        typeof(AdvertisingConfiguration),
                        false);

                if (EditorGUI.EndChangeCheck())
                {
                    _catalog = _configuration?.Catalog;
                    _providerIndex = 0;
                    InvalidateCreationHealth();
                }

                if (_configuration == null)
                {
                    EditorGUILayout.HelpBox(
                        "Create or select an Advertising Configuration. It owns the catalog, Ads consent workflow, Primary Consent Provider, and global access policy.",
                        MessageType.Warning);
                    _catalog = (AdvertisingCatalog)EditorGUILayout.ObjectField(
                        "Catalog To Adopt",
                        _catalog,
                        typeof(AdvertisingCatalog),
                        false);
                }
                else
                {
                    DrawConfiguration();
                    _catalog = _configuration.Catalog;
                }

                DrawCatalogActions();

                if (_catalog == null)
                {
                    EditorGUILayout.HelpBox("Create or select an Advertising Catalog.", MessageType.Warning);
                    return;
                }

                if (_catalog.Providers.Count == 0)
                {
                    EditorGUILayout.HelpBox("Add a provider before creating an ad placement.", MessageType.Warning);
                    return;
                }

                bool canCreate = DrawCreationHealth();

                UnityAdvertisingProviderFactoryAsset provider =
                    DrawProviderSelector();

                if (provider == null)
                {
                    EditorGUILayout.HelpBox("The selected provider reference is missing.", MessageType.Error);
                    return;
                }

                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                DrawAdTypes(provider, canCreate);
                EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
                if (DrawBindings(provider))
                {
                    InvalidateCreationHealth();
                }
                EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
                DrawShowConditions(provider);
                EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
                DrawValidation();
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawConfiguration()
        {
            var serialized = new SerializedObject(_configuration);
            serialized.Update();
            SerializedProperty catalog = serialized.FindProperty("catalog");
            SerializedProperty consentEnabled =
                serialized.FindProperty("consentEnabled");
            SerializedProperty primary =
                serialized.FindProperty("primaryConsentProvider");
            SerializedProperty accessPolicy =
                serialized.FindProperty("accessPolicyFactory");

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(catalog, new GUIContent("Catalog"));
                AdvertisingConfigurationEditorGUI.DrawConsentFields(catalog, consentEnabled, primary);

                EditorGUILayout.PropertyField(
                    accessPolicy,
                    new GUIContent(
                        "Access Policy (Optional)",
                        "Optional global advertising gate. When empty, all configured placements remain eligible before their own show conditions are evaluated."));
            }

            if (serialized.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(_configuration);
                _providerIndex = 0;
                AdvertisingConsentProviderEditorIntegrationRegistry
                    .Invalidate();
            }

            DrawConsentHealth();

            if (_configuration.ConsentEnabled &&
                _configuration.PrimaryConsentProvider != null)
            {
                AdvertisingConsentProviderEditorIntegrationRegistry
                    .DrawStatus(_configuration.PrimaryConsentProvider);
            }
        }

        private List<string> GetCreationErrors()
        {
            if (_creationErrors == null ||
                _creationHealthCatalog != _catalog)
            {
                _creationErrors = AdvertisingCatalogEditorUtility
                    .GetCreationBlockingErrors(_catalog);
                _creationHealthCatalog = _catalog;
            }

            return _creationErrors;
        }

        private void InvalidateCreationHealth()
        {
            _creationErrors = null;
            _creationHealthCatalog = null;
        }
    }
}
