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
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    DrawCatalogSummary(catalog, false);
                }
            }
            else
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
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
                if (EditorUiLayout.CompactButton("Validate", tooltip: "Validate this catalog and cross-catalog IDs."))
                {
                    RefreshValidation();
                }
            }
        }

        private void DrawCatalogSummary(IAPCatalog catalog, bool isStacked)
        {
            EditorGUILayout.LabelField(_catalogCount, EditorStyles.boldLabel);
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
                EditorGUILayout.LabelField("No products configured.", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            for (int index = 0; index < _productRows.Count; index++)
            {
                ProductSummarySnapshot row = _productRows[index];
                if (EditorUiList.SelectableRow(row.Primary, row.Secondary, row.Badge, false))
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
                _productRows.Add(new ProductSummarySnapshot( catalog.Entries[index], index));
            }
            _productRowsDirty = false;
        }

        private void InvalidateProductRows()
        {
            _productRowsDirty = true;
            Repaint();
        }

        private UndoPropertyModification[] OnPostprocessModifications(UndoPropertyModification[] modifications)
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
            _validationMessages = IAPCatalogEditorUtility.ValidateCatalog((IAPCatalog)target);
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

            public ProductSummarySnapshot(IAPCatalogEntry entry, int index)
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
                string currency = string.IsNullOrWhiteSpace(_fallbackCurrencyCode)
                    ? string.Empty
                    : " " + _fallbackCurrencyCode.Trim().ToUpperInvariant();
                string resolvedGoogle = string.IsNullOrWhiteSpace(_googlePlayId)
                    ? "Uses Product ID"
                    : _googlePlayId;
                string resolvedApple = string.IsNullOrWhiteSpace(_appleAppStoreId)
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
                EditorGUILayout.HelpBox(_validationMessages[index], MessageType.Error);
            }
        }
    }
}
