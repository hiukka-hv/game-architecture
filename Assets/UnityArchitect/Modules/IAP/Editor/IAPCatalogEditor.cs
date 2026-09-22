using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [CustomEditor(typeof(IAPCatalog))]
    public sealed class IAPCatalogEditor : UnityEditor.Editor
    {
        private List<string> _validationMessages = new List<string>();
        private readonly List<ProductSummarySnapshot> _productRows =
            new List<ProductSummarySnapshot>();
        private readonly GUIContent _catalogCount = new GUIContent();
        private bool _productRowsDirty = true;

        private void OnEnable()
        {
            Undo.undoRedoPerformed += InvalidateProductRows;
            Undo.postprocessModifications += OnPostprocessModifications;
            EditorApplication.projectChanged += InvalidateProductRows;
            RefreshValidation();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= InvalidateProductRows;
            Undo.postprocessModifications -= OnPostprocessModifications;
            EditorApplication.projectChanged -= InvalidateProductRows;
        }

        public override void OnInspectorGUI()
        {
            EditorUiLayout.DrawPageHeader(
                "IAP Product Catalog",
                "Edit products in IAP Manager so Catalog, fulfillment and " +
                "verification stay visible in one workflow.");

            IAPCatalog catalog = (IAPCatalog)target;
            EnsureProductRows(catalog);
            if (EditorGUIUtility.currentViewWidth >= 360f)
            {
                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.helpBox))
                {
                    DrawCatalogSummary(catalog, false);
                }
            }
            else
            {
                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    DrawCatalogSummary(catalog, true);
                }
            }

            DrawProductSummary(catalog);
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawValidation();

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (EditorUiLayout.CompactButton(
                        "Validate",
                        tooltip:
                            "Validate this catalog and cross-catalog IDs."))
                {
                    RefreshValidation();
                }
            }
        }

        private void DrawCatalogSummary(
            IAPCatalog catalog,
            bool isStacked)
        {
            EditorGUILayout.LabelField(
                _catalogCount,
                EditorStyles.boldLabel);
            if (!isStacked)
            {
                GUILayout.FlexibleSpace();
            }

            if (EditorUiLayout.PrimaryButton(
                    "Open IAP Manager",
                    isStacked ? 0f : 132f,
                    tooltip:
                        "Open the complete IAP authoring workflow."))
            {
                IAPManagerWindow.Open(catalog);
            }
        }

        private void DrawProductSummary(IAPCatalog catalog)
        {
            if (_productRows.Count == 0)
            {
                EditorGUILayout.LabelField(
                    "No products configured.",
                    EditorStyles.centeredGreyMiniLabel);
                return;
            }

            for (int index = 0; index < _productRows.Count; index++)
            {
                ProductSummarySnapshot row = _productRows[index];
                if (EditorUiList.SelectableRow(
                        row.Primary,
                        row.Secondary,
                        row.Badge,
                        false))
                {
                    IAPManagerWindow.Open(catalog);
                }
            }
        }

        private void EnsureProductRows(IAPCatalog catalog)
        {
            int count = catalog?.Entries.Count ?? 0;
            if (_productRowsDirty || count != _productRows.Count)
            {
                RebuildProductRows(catalog);
            }
        }

        private void RebuildProductRows(IAPCatalog catalog)
        {
            _productRows.Clear();
            int count = catalog?.Entries.Count ?? 0;
            _catalogCount.text = $"Products: {count}";
            _catalogCount.tooltip =
                "Number of products in this IAP Catalog.";
            for (int index = 0; index < count; index++)
            {
                _productRows.Add(
                    new ProductSummarySnapshot(
                        catalog.Entries[index],
                        index));
            }
            _productRowsDirty = false;
        }

        private void InvalidateProductRows()
        {
            _productRowsDirty = true;
            Repaint();
        }

        private UndoPropertyModification[] OnPostprocessModifications(
            UndoPropertyModification[] modifications)
        {
            if (modifications == null)
            {
                return modifications;
            }

            for (int index = 0; index < modifications.Length; index++)
            {
                if (modifications[index].currentValue?.target == target ||
                    modifications[index].previousValue?.target == target)
                {
                    InvalidateProductRows();
                    break;
                }
            }

            return modifications;
        }

        private void RefreshValidation()
        {
            IAPCatalogEditorUtility.Invalidate();
            RebuildProductRows((IAPCatalog)target);
            _validationMessages = IAPCatalogEditorUtility.ValidateCatalog(
                (IAPCatalog)target);
        }

        private sealed class ProductSummarySnapshot
        {
            private readonly IAPCatalogEntry _entry;
            private readonly string _id;
            private readonly IAPProductType _productType;
            private readonly string _googlePlayId;
            private readonly string _appleAppStoreId;
            private readonly string _fallbackTitle;
            private readonly string _fallbackDescription;
            private readonly double _fallbackPrice;
            private readonly string _fallbackCurrencyCode;

            public ProductSummarySnapshot(
                IAPCatalogEntry entry,
                int index)
            {
                _entry = entry;
                if (entry == null)
                {
                    Primary = new GUIContent(
                        "Missing Product",
                        $"Catalog entry {index + 1} has no product value.");
                    Secondary = new GUIContent("Reference required");
                    Badge = new GUIContent("Error");
                    return;
                }

                _id = entry.Id ?? string.Empty;
                _productType = entry.ProductType;
                _googlePlayId = entry.GooglePlayId ?? string.Empty;
                _appleAppStoreId = entry.AppleAppStoreId ?? string.Empty;
                _fallbackTitle = entry.FallbackTitle ?? string.Empty;
                _fallbackDescription =
                    entry.FallbackDescription ?? string.Empty;
                _fallbackPrice = entry.FallbackPrice;
                _fallbackCurrencyCode =
                    entry.FallbackCurrencyCode ?? string.Empty;

                string displayId = string.IsNullOrWhiteSpace(_id)
                    ? "Missing Product ID"
                    : _id;
                string currency = string.IsNullOrWhiteSpace(
                    _fallbackCurrencyCode)
                    ? string.Empty
                    : " " + _fallbackCurrencyCode.Trim().ToUpperInvariant();
                string resolvedGoogle = string.IsNullOrWhiteSpace(
                    _googlePlayId)
                    ? "Uses Product ID"
                    : _googlePlayId;
                string resolvedApple = string.IsNullOrWhiteSpace(
                    _appleAppStoreId)
                    ? "Uses Product ID"
                    : _appleAppStoreId;
                string tooltip =
                    $"Google: {resolvedGoogle}\n" +
                    $"iOS: {resolvedApple}\n" +
                    $"Fallback: {_fallbackTitle}\n" +
                    _fallbackDescription;

                Primary = new GUIContent(displayId, tooltip);
                Secondary = new GUIContent(
                    $"{_productType} · {_fallbackPrice:0.##}{currency}",
                    tooltip);
                bool usesDefaultIds =
                    string.IsNullOrWhiteSpace(_googlePlayId) &&
                    string.IsNullOrWhiteSpace(_appleAppStoreId);
                Badge = new GUIContent(
                    string.IsNullOrWhiteSpace(_id)
                        ? "Error"
                        : usesDefaultIds ? "Uses ID" : "Mapped",
                    tooltip);
            }

            public GUIContent Primary { get; }

            public GUIContent Secondary { get; }

            public GUIContent Badge { get; }

            public bool Matches(IAPCatalogEntry entry)
            {
                return ReferenceEquals(_entry, entry) &&
                       (entry == null ||
                        string.Equals(_id, entry.Id ?? string.Empty,
                            StringComparison.Ordinal) &&
                        _productType == entry.ProductType &&
                        string.Equals(
                            _googlePlayId,
                            entry.GooglePlayId ?? string.Empty,
                            StringComparison.Ordinal) &&
                        string.Equals(
                            _appleAppStoreId,
                            entry.AppleAppStoreId ?? string.Empty,
                            StringComparison.Ordinal) &&
                        string.Equals(
                            _fallbackTitle,
                            entry.FallbackTitle ?? string.Empty,
                            StringComparison.Ordinal) &&
                        string.Equals(
                            _fallbackDescription,
                            entry.FallbackDescription ?? string.Empty,
                            StringComparison.Ordinal) &&
                        _fallbackPrice.Equals(entry.FallbackPrice) &&
                        string.Equals(
                            _fallbackCurrencyCode,
                            entry.FallbackCurrencyCode ?? string.Empty,
                            StringComparison.Ordinal));
            }
        }

        private void DrawValidation()
        {
            if (_validationMessages.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Catalog product IDs, store mappings and fallback " +
                    "metadata are valid.",
                    MessageType.Info);
                return;
            }

            for (int index = 0;
                 index < _validationMessages.Count;
                 index++)
            {
                EditorGUILayout.HelpBox(
                    _validationMessages[index],
                    MessageType.Error);
            }
        }
    }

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
            new GUIContent(
                "Use Product ID For Stores",
                "Keep store IDs empty and resolve them to Product ID.");
        private static readonly GUIContent GooglePlayIdContent =
            new GUIContent(
                "Google Play ID",
                "Leave blank to use the stable Product ID.");
        private static readonly GUIContent AppleAppStoreIdContent =
            new GUIContent(
                "Apple App Store ID",
                "Leave blank to use the stable Product ID.");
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

        public IAPProductCreatePopup(
            IAPCatalog catalog,
            string initialProductId = "")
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
            _productId = EditorUiLayout.DrawFocusedTextField(
                ProductIdContent,
                _productId,
                ProductIdControl);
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

            _productType = (IAPProductType)EditorGUILayout.EnumPopup(
                ProductTypeContent,
                _productType);
            _useProductIdForStores = EditorGUILayout.Toggle(
                UseProductIdContent,
                _useProductIdForStores);

            if (_useProductIdForStores)
            {
                EditorGUILayout.LabelField(
                    GooglePlayIdContent,
                    _resolvedStoreIdContent);
                EditorGUILayout.LabelField(
                    AppleAppStoreIdContent,
                    _resolvedStoreIdContent);
            }
            else
            {
                DrawStoreIdField(
                    GooglePlayIdContent,
                    ref _googlePlayId,
                    _productId,
                    GooglePlayIdControl);
                DrawStoreIdField(
                    AppleAppStoreIdContent,
                    ref _appleAppStoreId,
                    _productId,
                    AppleAppStoreIdControl);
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
                if (EditorUiLayout.CompactButton(
                        "Cancel",
                        EditorUiMetrics.StandardActionWidth))
                {
                    editorWindow.Close();
                }

                using (EditorUiProperty.AuthoringBusyScope(
                           string.IsNullOrWhiteSpace(_productId)))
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

        private void DrawStoreIdField(
            GUIContent label,
            ref string value,
            string productId,
            string controlName)
        {
            value = EditorUiLayout.DrawFocusedTextField(
                label,
                value,
                controlName);

            if (string.IsNullOrWhiteSpace(value))
            {
                _resolvedIdValueContent.text =
                    string.IsNullOrWhiteSpace(productId)
                        ? "<enter Product ID>"
                        : productId.Trim();
                EditorGUILayout.LabelField(
                    ResolvedIdContent,
                    _resolvedIdValueContent,
                    EditorStyles.miniLabel);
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
