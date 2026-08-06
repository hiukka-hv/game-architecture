using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [CustomEditor(typeof(IAPCatalog))]
    public sealed class IAPCatalogEditor : UnityEditor.Editor
    {
        private SerializedProperty _entries;

        private void OnEnable()
        {
            _entries = serializedObject.FindProperty("entries");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Use stable app product IDs in gameplay code. Store-specific " +
                "IDs are selected by the Unity adapter at runtime. Local " +
                "metadata is only a fallback until the store responds.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(
                    _entries,
                    new GUIContent("Products"),
                    true);
            }

            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(8f);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button(
                            "Create Product...",
                            GUILayout.Height(30f)))
                    {
                        PopupWindow.Show(
                            GUILayoutUtility.GetLastRect(),
                            new IAPProductCreatePopup(
                                (IAPCatalog)target));
                    }
                }

                if (GUILayout.Button(
                        "Validate Catalog",
                        GUILayout.Height(30f)))
                {
                    ValidateCatalog();
                }
            }
        }

        private void ValidateCatalog()
        {
            IAPCatalogEditorUtility.Invalidate();
            List<string> errors =
                IAPCatalogEditorUtility.ValidateCatalog(
                    (IAPCatalog)target);

            EditorUtility.DisplayDialog(
                "IAP Catalog Validation",
                errors.Count == 0
                    ? "Catalog product IDs, store mappings and fallback metadata are valid."
                    : string.Join("\n\n", errors),
                "OK");
        }
    }

    internal sealed class IAPProductCreatePopup : PopupWindowContent
    {
        private const float Width = 440f;
        private const float Height = 390f;

        private readonly IAPCatalog _catalog;

        private string _productId = string.Empty;
        private IAPProductType _productType = IAPProductType.Consumable;
        private bool _useProductIdForStores = true;
        private string _googlePlayId = string.Empty;
        private string _appleAppStoreId = string.Empty;
        private string _fallbackTitle = string.Empty;
        private string _fallbackDescription = string.Empty;
        private double _fallbackPrice;
        private string _fallbackCurrencyCode = "USD";
        private string _error = string.Empty;

        public IAPProductCreatePopup(IAPCatalog catalog)
        {
            _catalog = catalog
                ? catalog
                : throw new ArgumentNullException(nameof(catalog));
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(Width, Height);
        }

        public override void OnGUI(Rect rect)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(
                "Create IAP Product",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "The app product ID is the stable ID used by gameplay code. " +
                "Store IDs may be different.",
                MessageType.Info);

            _productId = EditorGUILayout.TextField(
                new GUIContent("Product ID"),
                _productId);
            _productType = (IAPProductType)EditorGUILayout.EnumPopup(
                new GUIContent("Product Type"),
                _productType);
            _useProductIdForStores = EditorGUILayout.Toggle(
                new GUIContent("Same ID For Stores"),
                _useProductIdForStores);

            using (new EditorGUI.DisabledScope(
                       _useProductIdForStores))
            {
                _googlePlayId = EditorGUILayout.TextField(
                    new GUIContent("Google Play ID"),
                    _googlePlayId);
                _appleAppStoreId = EditorGUILayout.TextField(
                    new GUIContent("Apple App Store ID"),
                    _appleAppStoreId);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(
                "Offline Fallback",
                EditorStyles.boldLabel);
            _fallbackTitle = EditorGUILayout.TextField(
                new GUIContent("Title"),
                _fallbackTitle);
            EditorGUILayout.LabelField("Description");
            _fallbackDescription = EditorGUILayout.TextArea(
                _fallbackDescription,
                GUILayout.Height(48f));
            _fallbackPrice = EditorGUILayout.DoubleField(
                new GUIContent("Price"),
                _fallbackPrice);
            _fallbackCurrencyCode = EditorGUILayout.TextField(
                new GUIContent("Currency"),
                _fallbackCurrencyCode);

            if (!string.IsNullOrWhiteSpace(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);
            }

            GUILayout.FlexibleSpace();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Cancel", GUILayout.Height(28f)))
                {
                    editorWindow.Close();
                }

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           string.IsNullOrWhiteSpace(_productId)))
                {
                    if (GUILayout.Button(
                            "Create Product",
                            GUILayout.Height(28f)))
                    {
                        TryCreateProduct();
                    }
                }
            }
        }

        private void TryCreateProduct()
        {
            try
            {
                string googlePlayId = _useProductIdForStores
                    ? _productId
                    : _googlePlayId;
                string appleAppStoreId = _useProductIdForStores
                    ? _productId
                    : _appleAppStoreId;
                IAPProductDefinition definition =
                    new IAPProductDefinition(
                        _productId,
                        _productType,
                        googlePlayId,
                        appleAppStoreId,
                        _fallbackTitle,
                        _fallbackDescription,
                        Convert.ToDecimal(_fallbackPrice),
                        _fallbackCurrencyCode);
                string conflict =
                    IAPCatalogEditorUtility.FindProductConflict(
                        definition.Id,
                        definition.GooglePlayId,
                        definition.AppleAppStoreId);

                if (!string.IsNullOrEmpty(conflict))
                {
                    _error = conflict;
                    return;
                }

                AddToCatalog(definition);
                _error = string.Empty;
                editorWindow.Close();
            }
            catch (Exception exception)
            {
                _error = exception.Message;
            }
        }

        private void AddToCatalog(IAPProductDefinition definition)
        {
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create IAP Product");

            try
            {
                Undo.RecordObject(_catalog, "Create IAP Product");

                SerializedObject serializedCatalog =
                    new SerializedObject(_catalog);
                serializedCatalog.Update();
                SerializedProperty entries =
                    serializedCatalog.FindProperty("entries");
                int index = entries.arraySize;
                entries.arraySize++;
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);

                entry.FindPropertyRelative("id").stringValue =
                    definition.Id;
                entry.FindPropertyRelative("productType").intValue =
                    (int)definition.Type;
                entry.FindPropertyRelative("googlePlayId").stringValue =
                    definition.GooglePlayId;
                entry.FindPropertyRelative("appleAppStoreId").stringValue =
                    definition.AppleAppStoreId;
                entry.FindPropertyRelative("fallbackTitle").stringValue =
                    definition.FallbackTitle;
                entry.FindPropertyRelative("fallbackDescription")
                    .stringValue = definition.FallbackDescription;
                entry.FindPropertyRelative("fallbackPrice").doubleValue =
                    Convert.ToDouble(definition.FallbackPrice);
                entry.FindPropertyRelative("fallbackCurrencyCode")
                    .stringValue = definition.FallbackCurrencyCode;

                serializedCatalog.ApplyModifiedProperties();
                EditorUtility.SetDirty(_catalog);
                IAPCatalogEditorUtility.Invalidate();
                List<string> errors =
                    IAPCatalogEditorUtility.ValidateCatalog(_catalog);

                if (errors.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Product creation did not pass validation:\n- " +
                        string.Join("\n- ", errors));
                }

                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undoGroup);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undoGroup);
                IAPCatalogEditorUtility.Invalidate();
                throw;
            }
        }
    }
}
