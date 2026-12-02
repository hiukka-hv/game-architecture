using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    internal sealed class IAPProductCreatePopup : PopupWindowContent
    {
        private const float Width = 420f;
        private const float Height = 410f;
        private const float FallbackDescriptionHeight = 54f;
        private const string ProductIdControl = "IAP.ProductCreate.Id";
        private const string GooglePlayIdControl =
            "IAP.ProductCreate.GoogleId";
        private const string AppleAppStoreIdControl =
            "IAP.ProductCreate.AppleId";
        private const string FallbackTitleControl =
            "IAP.ProductCreate.Title";
        private const string FallbackDescriptionControl =
            "IAP.ProductCreate.Description";
        private const string FallbackPriceControl =
            "IAP.ProductCreate.Price";
        private const string FallbackCurrencyControl =
            "IAP.ProductCreate.Currency";
        private static readonly GUIContent ProductIdContent =
            new GUIContent("Product ID");
        private static readonly GUIContent ProductTypeContent =
            new GUIContent("Product Type");
        private static readonly GUIContent UseProductIdContent =
            new GUIContent("Use Product ID For Stores", "Keep store IDs empty and resolve them to Product ID.");
        private static readonly GUIContent GooglePlayIdContent =
            new GUIContent("Google Play ID", "Leave blank to use the stable Product ID.");
        private static readonly GUIContent AppleAppStoreIdContent =
            new GUIContent("Apple App Store ID", "Leave blank to use the stable Product ID.");
        private static readonly GUIContent TitleContent =
            new GUIContent("Title");
        private static readonly GUIContent DescriptionContent =
            new GUIContent("Description");
        private static readonly GUIContent PriceContent =
            new GUIContent("Price");
        private static readonly GUIContent CurrencyContent =
            new GUIContent("ISO Currency");
        private static readonly GUIContent ResolvedIdContent =
            new GUIContent("Resolved ID");
        private readonly IAPCatalog _catalog;
        private readonly GUIContent _resolvedStoreIdContent =
            new GUIContent("Uses Product ID: <enter Product ID>");
        private readonly GUIContent _resolvedIdValueContent =
            new GUIContent();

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
        private bool _isProductIdFocusPending = true;

        public IAPProductCreatePopup(IAPCatalog catalog, string initialProductId = "")
        {
            _catalog = catalog
                ? catalog
                : throw new ArgumentNullException(nameof(catalog));
            _productId = initialProductId ?? string.Empty;
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(Width, Height);
        }

        public override void OnGUI(Rect rect)
        {
            Event currentEvent = Event.current;
            if (_isProductIdFocusPending &&
                currentEvent.rawType == EventType.MouseDown)
            {
                _isProductIdFocusPending = false;
            }

            EditorUiLayout.DrawPageHeader(
                "Create IAP Product",
                "The app product ID is the stable ID used by gameplay code. " +
                "Store IDs may be different.");

            EditorGUI.BeginChangeCheck();
            _productId = EditorUiLayout.DrawFocusedTextField(ProductIdContent, _productId, ProductIdControl);
            if (EditorGUI.EndChangeCheck())
            {
                UpdateResolvedStoreIdContent();
            }
            if (_isProductIdFocusPending &&
                currentEvent.type == EventType.Repaint)
            {
                EditorGUI.FocusTextInControl(ProductIdControl);
                _isProductIdFocusPending = false;
                editorWindow?.Repaint();
            }

            _productType = (IAPProductType)EditorGUILayout.EnumPopup(ProductTypeContent, _productType);
            _useProductIdForStores = EditorGUILayout.Toggle(UseProductIdContent, _useProductIdForStores);

            if (_useProductIdForStores)
            {
                EditorGUILayout.LabelField(GooglePlayIdContent, _resolvedStoreIdContent);
                EditorGUILayout.LabelField(AppleAppStoreIdContent, _resolvedStoreIdContent);
            }
            else
            {
                DrawStoreIdField(GooglePlayIdContent, ref _googlePlayId, _productId, GooglePlayIdControl);
                DrawStoreIdField(AppleAppStoreIdContent, ref _appleAppStoreId, _productId, AppleAppStoreIdControl);
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader(
                    "Offline Fallback",
                    "Shown in the Editor or while localized store metadata " +
                    "is unavailable.");
                _fallbackTitle = EditorUiLayout.DrawFocusedTextField(
                    TitleContent,
                    _fallbackTitle,
                    FallbackTitleControl);
                _fallbackDescription = EditorUiLayout.DrawFocusedTextArea(
                    DescriptionContent,
                    _fallbackDescription,
                    FallbackDescriptionControl,
                    FallbackDescriptionHeight);
                _fallbackPrice = Math.Max(
                    0d,
                    EditorUiLayout.DrawFocusedDoubleField(
                        PriceContent,
                        _fallbackPrice,
                        FallbackPriceControl));
                _fallbackCurrencyCode = EditorUiLayout.DrawFocusedTextField(
                    CurrencyContent,
                    _fallbackCurrencyCode,
                    FallbackCurrencyControl);
            }

            if (!string.IsNullOrWhiteSpace(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);
            }

            GUILayout.FlexibleSpace();

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (EditorUiLayout.CompactButton("Cancel", EditorUiMetrics.StandardActionWidth))
                {
                    editorWindow.Close();
                }

                using (EditorUiProperty.AuthoringBusyScope(string.IsNullOrWhiteSpace(_productId)))
                {
                    if (EditorUiLayout.CompactButton(
                            "Create",
                            EditorUiMetrics.StandardActionWidth,
                            "Create the configured IAP product."))
                    {
                        TryCreateProduct();
                    }
                }
            }
        }

        private void DrawStoreIdField(GUIContent label, ref string value, string productId, string controlName)
        {
            value = EditorUiLayout.DrawFocusedTextField(label, value, controlName);

            if (string.IsNullOrWhiteSpace(value))
            {
                _resolvedIdValueContent.text =
                    string.IsNullOrWhiteSpace(productId)
                        ? "<enter Product ID>"
                        : productId.Trim();
                EditorGUILayout.LabelField(ResolvedIdContent, _resolvedIdValueContent, EditorStyles.miniLabel);
            }
        }

        private void UpdateResolvedStoreIdContent()
        {
            string resolvedId = string.IsNullOrWhiteSpace(_productId)
                ? "<enter Product ID>"
                : _productId.Trim();
            _resolvedStoreIdContent.text = "Uses Product ID: " + resolvedId;
        }

        private void TryCreateProduct()
        {
            try
            {
                string googlePlayId = _useProductIdForStores
                    ? string.Empty
                    : _googlePlayId;
                string appleAppStoreId = _useProductIdForStores
                    ? string.Empty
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
