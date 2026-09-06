using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    internal sealed class IAPProductListGUI
    {
        private const float ProductListWidth = 250f;
        private const float WideLayoutThreshold = 720f;
        private const float FallbackDescriptionHeight = 54f;
        private const string ProductIdControl = "IAP.Product.Id";
        private const string ProductTypeControl = "IAP.Product.Type";
        private const string GooglePlayIdControl = "IAP.Product.GoogleId";
        private const string AppleAppStoreIdControl = "IAP.Product.AppleId";
        private const string FallbackTitleControl = "IAP.Product.Title";
        private const string FallbackDescriptionControl =
            "IAP.Product.Description";
        private const string FallbackPriceControl = "IAP.Product.Price";
        private const string FallbackCurrencyControl =
            "IAP.Product.Currency";
        private static readonly GUILayoutOption[] FixedListOptions =
        {
            GUILayout.Width(ProductListWidth),
            GUILayout.MinHeight(120f)
        };
        private static readonly GUILayoutOption[] FlexibleListOptions =
        {
            GUILayout.MinHeight(100f)
        };
        private static readonly GUILayoutOption[] ScrollOptions =
        {
            GUILayout.MinHeight(84f)
        };
        private static readonly GUILayoutOption[] DetailOptions =
        {
            GUILayout.ExpandWidth(true)
        };
        private static readonly GUILayoutOption[] EmptyRowOptions =
        {
            GUILayout.Height(EditorUiMetrics.ListSingleLineHeight)
        };
        private static readonly GUILayoutOption[] ToolbarLabelOptions =
        {
            GUILayout.Width(100f)
        };
        private static readonly GUILayoutOption[] ToolbarSearchOptions =
        {
            GUILayout.MinWidth(100f),
            GUILayout.MaxWidth(220f),
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUILayoutOption[] ToolbarSearchCompactOptions =
        {
            GUILayout.ExpandWidth(true),
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUILayoutOption[] ToolbarAddOptions =
        {
            GUILayout.Width(42f),
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUIContent AddContent = new GUIContent(
            "Add",
            "Add a product to this IAP Catalog.");
        private static readonly GUIContent ProductIdContent =
            new GUIContent("Product ID");
        private static readonly GUIContent ProductTypeContent =
            new GUIContent("Product Type");
        private static readonly GUIContent TitleContent =
            new GUIContent("Title");
        private static readonly GUIContent DescriptionContent =
            new GUIContent("Description");
        private static readonly GUIContent PriceContent =
            new GUIContent("Price");
        private static readonly GUIContent CurrencyContent =
            new GUIContent("ISO Currency");
        private static readonly GUIContent GooglePlayIdContent =
            new GUIContent(
                "Google Play ID",
                "Leave blank to use the stable Product ID.");
        private static readonly GUIContent AppleAppStoreIdContent =
            new GUIContent(
                "Apple App Store ID",
                "Leave blank to use the stable Product ID.");

        private IAPCatalog _catalog;
        private SerializedObject _serializedCatalog;
        private SerializedProperty _entries;
        private Vector2 _listScroll;
        private string _search = string.Empty;
        private int _selectedIndex;
        private ProductRowSnapshot[] _rowSnapshots =
            Array.Empty<ProductRowSnapshot>();
        private readonly EditorUiList.SearchFilter<ProductRowSnapshot>
            _filter =
                new EditorUiList.SearchFilter<ProductRowSnapshot>(
                    MatchesSearch);
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _productCountContent =
            new GUIContent("Products (0)");
        private bool _snapshotDirty = true;
        private int _snapshotVersion;

        public bool Draw(IAPCatalog catalog)
        {
            Bind(catalog);

            if (_serializedCatalog == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign or create a Catalog before adding products.",
                    MessageType.Info);
                return false;
            }

            _serializedCatalog.Update();
            _entries = _serializedCatalog.FindProperty("entries");
            if (_snapshotDirty ||
                _rowSnapshots.Length != _entries.arraySize)
            {
                RefreshRowSnapshots();
            }

            ClampSelection();
            DrawToolbar();

            if (_entries.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "The Catalog has no products. Add a stable Product ID " +
                    "to continue.",
                    MessageType.Warning);
            }
            else if (EditorGUIUtility.currentViewWidth >=
                     WideLayoutThreshold)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawProductList(ProductListWidth);
                    DrawSelectedProduct();
                }
            }
            else
            {
                DrawProductList(0f);
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawSelectedProduct();
            }

            bool changed =
                _serializedCatalog.ApplyModifiedProperties();

            if (changed)
            {
                EditorUtility.SetDirty(_catalog);
                IAPCatalogEditorUtility.Invalidate();
                RefreshRowSnapshots();
            }

            return changed;
        }

        private void Bind(IAPCatalog catalog)
        {
            if (_catalog == catalog)
            {
                return;
            }

            _catalog = catalog;
            _serializedCatalog = catalog == null
                ? null
                : new SerializedObject(catalog);
            _entries = _serializedCatalog?.FindProperty("entries");
            _selectedIndex = 0;
            _listScroll = Vector2.zero;
            _snapshotDirty = true;
            _filter.Invalidate();
        }

        public void InvalidateSnapshot()
        {
            _snapshotDirty = true;
            _filter.Invalidate();
        }

        private void DrawToolbar()
        {
            if (EditorGUIUtility.currentViewWidth < 380f)
            {
                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.toolbar))
                {
                    GUILayout.Label(
                        _productCountContent,
                        EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    DrawAddButton();
                }

                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.toolbar))
                {
                    _search = GUILayout.TextField(
                        _search ?? string.Empty,
                        EditorStyles.toolbarSearchField,
                        ToolbarSearchCompactOptions);
                }

                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(
                    _productCountContent,
                    EditorStyles.boldLabel,
                    ToolbarLabelOptions);
                GUILayout.FlexibleSpace();
                _search = GUILayout.TextField(
                    _search ?? string.Empty,
                    EditorStyles.toolbarSearchField,
                    ToolbarSearchOptions);

                DrawAddButton();
            }
        }

        private void DrawAddButton()
        {
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                if (GUILayout.Button(
                        AddContent,
                        EditorStyles.toolbarButton,
                        ToolbarAddOptions))
                {
                    EditorUiLayout.ShowCenteredPopup(
                        new IAPProductCreatePopup(_catalog));
                }
            }
        }

        private void DrawProductList(float width)
        {
            GUILayoutOption[] options = width > 0f
                ? FixedListOptions
                : FlexibleListOptions;

            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       options))
            {
                _listScroll = EditorGUILayout.BeginScrollView(
                    _listScroll,
                    ScrollOptions);

                IReadOnlyList<int> visibleIndices =
                    _filter.GetVisibleIndices(
                        _rowSnapshots,
                        _search,
                        _snapshotVersion);
                bool anyVisible = false;
                for (int index = 0;
                     index < visibleIndices.Count;
                     index++)
                {
                    anyVisible = true;
                    DrawProductRow(
                        _rowSnapshots[visibleIndices[index]]);
                }

                if (!anyVisible)
                {
                    EditorGUILayout.LabelField(
                        "No matching products.",
                        EditorStyles.centeredGreyMiniLabel,
                        EmptyRowOptions);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawProductRow(ProductRowSnapshot row)
        {
            EditorUiProperty.UpdateContent(
                _primaryContent,
                row.Id,
                row.Tooltip);
            EditorUiProperty.UpdateContent(
                _secondaryContent,
                row.Summary,
                row.Tooltip);
            if (EditorUiList.SelectableRow(
                    _primaryContent,
                    _secondaryContent,
                    null,
                    row.EntryIndex == _selectedIndex))
            {
                _selectedIndex = row.EntryIndex;
                GUI.FocusControl(null);
            }
        }

        private void DrawSelectedProduct()
        {
            if (_selectedIndex < 0 ||
                _selectedIndex >= _entries.arraySize)
            {
                return;
            }

            SerializedProperty entry =
                _entries.GetArrayElementAtIndex(_selectedIndex);
            SerializedProperty id = entry.FindPropertyRelative("id");

            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       DetailOptions))
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                EditorUiLayout.DrawSectionHeader(
                    "Product & Store Mapping",
                    "Blank store IDs intentionally resolve to Product ID.");
                EditorUiLayout.DrawFocusedTextPropertyField(
                    id,
                    ProductIdContent,
                    ProductIdControl);
                EditorUiLayout.DrawFocusedPropertyField(
                    entry.FindPropertyRelative("productType"),
                    ProductTypeContent,
                    ProductTypeControl);
                DrawStoreIdField(
                    entry.FindPropertyRelative("googlePlayId"),
                    GooglePlayIdContent,
                    id.stringValue,
                    GooglePlayIdControl);
                DrawStoreIdField(
                    entry.FindPropertyRelative("appleAppStoreId"),
                    AppleAppStoreIdContent,
                    id.stringValue,
                    AppleAppStoreIdControl);

                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                EditorUiLayout.DrawSectionHeader(
                    "Offline Fallback",
                    "Shown until localized store metadata is available.");
                EditorUiLayout.DrawFocusedTextPropertyField(
                    entry.FindPropertyRelative("fallbackTitle"),
                    TitleContent,
                    FallbackTitleControl);
                EditorUiLayout.DrawFocusedTextAreaPropertyField(
                    entry.FindPropertyRelative("fallbackDescription"),
                    DescriptionContent,
                    FallbackDescriptionControl,
                    FallbackDescriptionHeight);
                SerializedProperty fallbackPrice =
                    entry.FindPropertyRelative("fallbackPrice");
                double previousFallbackPrice = fallbackPrice.doubleValue;
                EditorUiLayout.DrawFocusedDoublePropertyField(
                    fallbackPrice,
                    PriceContent,
                    FallbackPriceControl);
                if (!fallbackPrice.doubleValue.Equals(previousFallbackPrice))
                {
                    fallbackPrice.doubleValue = Math.Max(
                        0d,
                        fallbackPrice.doubleValue);
                }

                EditorUiLayout.DrawFocusedTextPropertyField(
                    entry.FindPropertyRelative("fallbackCurrencyCode"),
                    CurrencyContent,
                    FallbackCurrencyControl);

                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (EditorUiLayout.CompactButton(
                            "Remove...",
                            EditorUiMetrics.StandardActionWidth))
                    {
                        RemoveSelectedProduct(id.stringValue);
                    }
                }
            }
        }

        private static void DrawStoreIdField(
            SerializedProperty property,
            GUIContent label,
            string productId,
            string controlName)
        {
            EditorUiLayout.DrawFocusedTextPropertyField(
                property,
                label,
                controlName);

            if (!string.IsNullOrWhiteSpace(property.stringValue))
            {
                return;
            }

            string resolved = string.IsNullOrWhiteSpace(productId)
                ? "<missing Product ID>"
                : productId.Trim();
            EditorGUILayout.LabelField(
                "Resolved ID",
                resolved,
                EditorStyles.miniLabel);
        }

        private void RemoveSelectedProduct(string id)
        {
            string label = string.IsNullOrWhiteSpace(id)
                ? "this product"
                : $"product '{id}'";
            if (!EditorUtility.DisplayDialog(
                    "Remove IAP Product",
                    $"Remove {label} from this Catalog?",
                    "Remove",
                    "Cancel"))
            {
                return;
            }

            Undo.RecordObject(_catalog, "Remove IAP Product");
            _entries.DeleteArrayElementAtIndex(_selectedIndex);
            ClampSelection();
        }

        private void ClampSelection()
        {
            if (_entries == null || _entries.arraySize == 0)
            {
                _selectedIndex = -1;
                return;
            }

            _selectedIndex = Mathf.Clamp(
                _selectedIndex,
                0,
                _entries.arraySize - 1);
        }

        private static bool MatchesSearch(
            ProductRowSnapshot row,
            string query)
        {
            return row != null &&
                   (Contains(row.Id, query) ||
                    Contains(row.GooglePlayId, query) ||
                    Contains(row.AppleAppStoreId, query) ||
                    Contains(row.Summary, query));
        }

        private void RefreshRowSnapshots()
        {
            if (_entries == null)
            {
                _rowSnapshots = Array.Empty<ProductRowSnapshot>();
                _productCountContent.text = "Products (0)";
                _snapshotDirty = false;
                _snapshotVersion++;
                _filter.Invalidate();
                return;
            }

            _productCountContent.text = $"Products ({_entries.arraySize})";
            var rows = new ProductRowSnapshot[_entries.arraySize];
            for (int index = 0; index < _entries.arraySize; index++)
            {
                SerializedProperty entry =
                    _entries.GetArrayElementAtIndex(index);
                string id = entry.FindPropertyRelative("id").stringValue;
                string displayId = string.IsNullOrWhiteSpace(id)
                    ? "<missing Product ID>"
                    : id;
                string summary = BuildProductSummary(entry);
                rows[index] = new ProductRowSnapshot(
                    index,
                    displayId,
                    entry.FindPropertyRelative("googlePlayId").stringValue,
                    entry.FindPropertyRelative("appleAppStoreId").stringValue,
                    summary,
                    displayId + "\n" + summary);
            }

            _rowSnapshots = rows;
            _snapshotDirty = false;
            _snapshotVersion++;
            _filter.Invalidate();
        }

        private static string BuildProductSummary(
            SerializedProperty entry)
        {
            SerializedProperty type =
                entry.FindPropertyRelative("productType");
            string typeLabel = type.enumValueIndex >= 0 &&
                               type.enumValueIndex <
                               type.enumDisplayNames.Length
                ? type.enumDisplayNames[type.enumValueIndex]
                : "Unknown";
            double price =
                entry.FindPropertyRelative("fallbackPrice").doubleValue;
            string currency = entry
                .FindPropertyRelative("fallbackCurrencyCode").stringValue;
            string fallback = string.IsNullOrWhiteSpace(currency)
                ? $"{price:0.##}"
                : $"{price:0.##} {currency.Trim().ToUpperInvariant()}";

            return $"{typeLabel}  •  {fallback}";
        }

        private static bool Contains(string value, string query)
        {
            return !string.IsNullOrEmpty(value) &&
                   value.IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsEditorBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }

        private sealed class ProductRowSnapshot
        {
            public int EntryIndex { get; }
            public string Id { get; }
            public string GooglePlayId { get; }
            public string AppleAppStoreId { get; }
            public string Summary { get; }
            public string Tooltip { get; }

            public ProductRowSnapshot(
                int entryIndex,
                string id,
                string googlePlayId,
                string appleAppStoreId,
                string summary,
                string tooltip)
            {
                EntryIndex = entryIndex;
                Id = id ?? string.Empty;
                GooglePlayId = googlePlayId ?? string.Empty;
                AppleAppStoreId = appleAppStoreId ?? string.Empty;
                Summary = summary ?? string.Empty;
                Tooltip = tooltip ?? string.Empty;
            }
        }
    }
}
