using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    internal sealed class IAPProductListGUI
    {
        private const float ProductListWidth = 260f;
        internal const float WideLayoutThreshold = 640f;
        private const float FallbackDescriptionHeight = 54f;
        private const float StackedListHeight = 160f;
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
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] FlexibleListOptions =
        {
            GUILayout.MinHeight(80f),
            GUILayout.MaxHeight(StackedListHeight),
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] DetailOptions =
        {
            GUILayout.ExpandWidth(true),
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] EmptyRowOptions =
        {
            GUILayout.Height(EditorUiMetrics.ListSingleLineHeight)
        };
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
        private Vector2 _detailScroll;
        private string _search = string.Empty;
        private string _newProductId = string.Empty;
        private bool _isRenaming;
        private string _renamedId;
        private string _renameError;
        private EditorUiSelectionSnapshot _renameSnapshot;
        private int _selectedIndex = -1;
        private string _selectedId;
        private string _selectionMessage = "Select a product to edit its details.";
        private bool _showStoreMapping = true;
        private bool _showFallback;
        private int _catalogDirtyCount;
        private bool _changedDuringDraw;
        private ProductRowSnapshot[] _rowSnapshots =
            Array.Empty<ProductRowSnapshot>();
        private readonly EditorUiList.SearchFilter<ProductRowSnapshot>
            _filter =
                new EditorUiList.SearchFilter<ProductRowSnapshot>(
                    MatchesSearch);
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _warningContent = new GUIContent("!", "Product needs attention.");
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

            Synchronize();
            _changedDuringDraw = false;
            if (EditorGUIUtility.currentViewWidth >=
                     WideLayoutThreshold)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawProductList(ProductListWidth);
                    GUILayout.Space(EditorUiMetrics.SectionSpacing);
                    DrawSelectedProduct();
                }
            }
            else
            {
                DrawProductList(0f);
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawSelectedProduct();
            }

            return ApplyEdits() || _changedDuringDraw;
        }

        internal void Bind(IAPCatalog catalog)
        {
            if (_catalog == catalog && (catalog != null || _serializedCatalog == null))
            {
                return;
            }

            _serializedCatalog?.Dispose();
            _catalog = catalog;
            _serializedCatalog = catalog == null
                ? null
                : new SerializedObject(catalog);
            _entries = _serializedCatalog?.FindProperty("entries");
            ClearSelection("Select a product to edit its details.");
            _listScroll = Vector2.zero;
            _detailScroll = Vector2.zero;
            _snapshotDirty = true;
            _filter.Invalidate();
        }

        public void InvalidateSnapshot()
        {
            _snapshotDirty = true;
            _filter.Invalidate();
        }

        public void Dispose()
        {
            _serializedCatalog?.Dispose();
            _serializedCatalog = null;
            _catalog = null;
            _entries = null;
            _rowSnapshots = Array.Empty<ProductRowSnapshot>();
            ClearSelection("Select a product to edit its details.");
            InvalidateSnapshot();
        }

        internal int SelectedIndex => _selectedIndex;
        internal int SnapshotVersion => _snapshotVersion;

        internal void Synchronize()
        {
            if (_serializedCatalog == null || _catalog == null)
            {
                return;
            }

            _serializedCatalog.Update();
            _entries = _serializedCatalog.FindProperty("entries");
            bool hasExternalChanges = _catalogDirtyCount != EditorUtility.GetDirtyCount(_catalog) ||
                                      _rowSnapshots.Length != _entries.arraySize;
            if (_snapshotDirty || hasExternalChanges)
            {
                RefreshRowSnapshots();
                if (hasExternalChanges)
                {
                    ReconcileSelection();
                }
            }
        }

        internal void SelectProduct(int index)
        {
            if (index < 0 || index >= _rowSnapshots.Length)
            {
                ClearSelection("Select a product to edit its details.");
                return;
            }

            CancelRename();
            _selectedIndex = index;
            _selectedId = _catalog.Entries[index]?.Id;
            _detailScroll = Vector2.zero;
        }

        private bool ApplyEdits()
        {
            string editedId = _selectedIndex >= 0 && _selectedIndex < _entries.arraySize
                ? _entries.GetArrayElementAtIndex(_selectedIndex)
                    .FindPropertyRelative("id").stringValue
                : null;
            if (!_serializedCatalog.ApplyModifiedProperties())
            {
                return false;
            }

            // A local edit owns the selected row, including an ID being repaired.
            _selectedId = editedId;
            EditorUtility.SetDirty(_catalog);
            IAPCatalogEditorUtility.Invalidate();
            RefreshRowSnapshots();
            return true;
        }

        private void DrawToolbar()
        {
            EditorUiLayout.DrawSectionHeader("Products");
            _search = EditorGUILayout.TextField(
                GUIContent.none,
                _search,
                EditorStyles.toolbarSearchField);
            using (new EditorGUILayout.HorizontalScope())
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                _newProductId = EditorGUILayout.TextField(_newProductId);
                if (EditorUiLayout.CompactButton("Add", 48f))
                {
                    EditorUiLayout.ShowCenteredPopup(
                        new IAPProductCreatePopup(_catalog, _newProductId));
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
                DrawToolbar();
                _listScroll = EditorGUILayout.BeginScrollView(
                    _listScroll);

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
                    string.IsNullOrEmpty(row.Warning) ? null : _warningContent,
                    row.EntryIndex == _selectedIndex))
            {
                SelectProduct(row.EntryIndex);
                GUI.FocusControl(null);
            }
        }

        private void DrawSelectedProduct()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, DetailOptions))
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                if (_selectedIndex < 0 || _selectedIndex >= _entries.arraySize)
                {
                    EditorGUILayout.HelpBox(_selectionMessage, MessageType.Info);
                    return;
                }

                SerializedProperty entry = _entries.GetArrayElementAtIndex(_selectedIndex);
                SerializedProperty id = entry.FindPropertyRelative("id");
                EditorUiLayout.DrawSectionHeader("Selected Product");
                if (EditorGUIUtility.currentViewWidth < 420f)
                {
                    DrawSelectedId(id);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawSelectedActions(true);
                    }
                }
                else
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawSelectedId(id);
                        DrawSelectedActions(false);
                    }
                }

                if (!string.IsNullOrEmpty(_renameError))
                {
                    EditorGUILayout.HelpBox(_renameError, MessageType.Warning);
                }

                _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);
                string warning = _rowSnapshots[_selectedIndex].Warning;
                if (!string.IsNullOrEmpty(warning))
                {
                    EditorGUILayout.HelpBox(warning, MessageType.Warning);
                }
                EditorUiLayout.DrawFocusedPropertyField(
                    entry.FindPropertyRelative("productType"),
                    ProductTypeContent,
                    ProductTypeControl);
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                _showStoreMapping = EditorGUILayout.Foldout(
                    _showStoreMapping, "Store Mapping", true);
                if (_showStoreMapping)
                {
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
                }

                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                _showFallback = EditorGUILayout.Foldout(
                    _showFallback, "Offline Fallback", true);
                if (_showFallback)
                {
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
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedId(SerializedProperty id)
        {
            if (_isRenaming)
            {
                _renamedId = EditorUiLayout.DrawFocusedTextField(
                    ProductIdContent, _renamedId, ProductIdControl);
                return;
            }

            Rect position = EditorGUILayout.GetControlRect();
            Rect valuePosition = EditorGUI.PrefixLabel(position, ProductIdContent);
            EditorGUI.SelectableLabel(valuePosition, id.stringValue, EditorStyles.textField);
        }

        private void DrawSelectedActions(bool expand)
        {
            if (_isRenaming)
            {
                if (DrawSelectedAction("Save", expand))
                {
                    _changedDuringDraw |= CommitRename(_renamedId);
                }

                if (DrawSelectedAction("Cancel", expand))
                {
                    CancelRename();
                }

                return;
            }

            if (DrawSelectedAction("Rename", expand))
            {
                BeginRename();
            }

            if (DrawSelectedAction("Remove", expand))
            {
                _changedDuringDraw |= RemoveSelectedProduct(
                    message => EditorUtility.DisplayDialog(
                        "Remove IAP Product", message, "Remove", "Cancel"));
                GUIUtility.ExitGUI();
            }
        }

        private static bool DrawSelectedAction(string label, bool expand)
        {
            return expand ? GUILayout.Button(label) : EditorUiLayout.CompactButton(label, 68f);
        }

        internal void BeginRename()
        {
            if (_selectedIndex < 0 || IsEditorBusy())
            {
                return;
            }

            _changedDuringDraw |= ApplyEdits();
            _renamedId = _selectedId;
            _renameError = null;
            _renameSnapshot = new EditorUiSelectionSnapshot(_catalog);
            _isRenaming = true;
        }

        internal void CancelRename()
        {
            _isRenaming = false;
            _renamedId = null;
            _renameError = null;
            _renameSnapshot = null;
        }

        internal bool CommitRename(string value)
        {
            if (!_isRenaming || _selectedIndex < 0 || _renameSnapshot == null ||
                !_renameSnapshot.IsCurrent())
            {
                _renameError = "The Catalog changed. Cancel and start Rename again.";
                return false;
            }

            string id;
            try
            {
                id = IAPProductId.Require(value?.Trim(), nameof(value));
            }
            catch (ArgumentException exception)
            {
                _renameError = exception.Message;
                return false;
            }

            for (int index = 0; index < _catalog.Entries.Count; index++)
            {
                if (index != _selectedIndex &&
                    string.Equals(_catalog.Entries[index]?.Id, id, StringComparison.Ordinal))
                {
                    _renameError = "Product ID already exists in this Catalog.";
                    return false;
                }
            }

            _entries.GetArrayElementAtIndex(_selectedIndex).FindPropertyRelative("id").stringValue = id;
            bool changed = ApplyEdits();
            CancelRename();
            return changed;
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

        internal bool RemoveSelectedProduct(Func<string, bool> confirm)
        {
            if (IsEditorBusy() || _catalog == null || _selectedIndex < 0)
            {
                return false;
            }

            _changedDuringDraw |= ApplyEdits();
            IAPCatalog owner = _catalog;
            int index = _selectedIndex;
            EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(owner);
            string label = string.IsNullOrWhiteSpace(_selectedId) ? "this product" : $"product '{_selectedId}'";
            if (!confirm($"Remove {label} from this Catalog?") ||
                _catalog != owner || _selectedIndex != index || !snapshot.IsCurrent())
            {
                InvalidateSnapshot();
                return false;
            }

            _serializedCatalog.Update();
            _entries = _serializedCatalog.FindProperty("entries");
            _entries.DeleteArrayElementAtIndex(index);
            ClearSelection("Product removed. Select a product to continue editing.");
            ApplyEdits();
            return true;
        }

        private void ClearSelection(string message)
        {
            CancelRename();
            _selectedIndex = -1;
            _selectedId = null;
            _selectionMessage = message;
        }

        private void ReconcileSelection()
        {
            if (_selectedIndex < 0)
            {
                return;
            }

            int resolved = -1;
            if (!string.IsNullOrWhiteSpace(_selectedId))
            {
                for (int index = 0; index < _catalog.Entries.Count; index++)
                {
                    if (!string.Equals(_catalog.Entries[index]?.Id, _selectedId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (resolved >= 0)
                    {
                        resolved = -1;
                        break;
                    }

                    resolved = index;
                }
            }

            if (resolved < 0)
            {
                ClearSelection("The selected Product ID changed, is missing, or is ambiguous. Select the intended row again.");
                return;
            }

            _selectedIndex = resolved;
        }

        private static bool MatchesSearch(
            ProductRowSnapshot row,
            string query)
        {
            return row != null &&
                   (Contains(row.Id, query) ||
                    Contains(row.GooglePlayId, query) ||
                    Contains(row.AppleAppStoreId, query) ||
                    Contains(row.Summary, query) ||
                    Contains(row.Title, query));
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
            ProductRowSnapshot[] rows = new ProductRowSnapshot[_entries.arraySize];
            Dictionary<string, int> ids = CountIdentities(item => item.Id);
            Dictionary<string, int> googleIds = CountIdentities(item => item.GooglePlayId?.Trim());
            Dictionary<string, int> appleIds = CountIdentities(item => item.AppleAppStoreId?.Trim());
            for (int index = 0; index < _entries.arraySize; index++)
            {
                SerializedProperty entry =
                    _entries.GetArrayElementAtIndex(index);
                string id = entry.FindPropertyRelative("id").stringValue;
                string displayId = string.IsNullOrWhiteSpace(id)
                    ? "<missing Product ID>"
                    : id;
                IAPCatalogEntry item = _catalog.Entries[index];
                string summary = BuildProductSummary(entry);
                if (!string.IsNullOrWhiteSpace(item?.FallbackTitle))
                {
                    summary = item.FallbackTitle + " • " + summary;
                }
                string warning = GetWarning(item, ids, googleIds, appleIds);
                rows[index] = new ProductRowSnapshot(
                    index,
                    displayId,
                    entry.FindPropertyRelative("googlePlayId").stringValue,
                    entry.FindPropertyRelative("appleAppStoreId").stringValue,
                    summary,
                    displayId + "\n" + summary + "\n" + warning,
                    item?.FallbackTitle,
                    warning);
            }

            _rowSnapshots = rows;
            _catalogDirtyCount = EditorUtility.GetDirtyCount(_catalog);
            _snapshotDirty = false;
            _snapshotVersion++;
            _filter.Invalidate();
        }

        private Dictionary<string, int> CountIdentities(Func<IAPCatalogEntry, string> selector)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (IAPCatalogEntry entry in _catalog.Entries)
            {
                string id = entry == null ? null : selector(entry);
                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                counts.TryGetValue(id, out int count);
                counts[id] = count + 1;
            }

            return counts;
        }

        private static string GetWarning(
            IAPCatalogEntry entry,
            Dictionary<string, int> ids,
            Dictionary<string, int> googleIds,
            Dictionary<string, int> appleIds)
        {
            if (entry == null)
            {
                return "Product entry is missing.";
            }

            try
            {
                entry.Validate();
            }
            catch (Exception exception)
            {
                return exception.Message;
            }

            if (ids.TryGetValue(entry.Id, out int count) && count > 1)
            {
                return "Product ID is duplicated in this Catalog.";
            }

            if (!string.IsNullOrWhiteSpace(entry.GooglePlayId) &&
                googleIds[entry.GooglePlayId.Trim()] > 1)
            {
                return "Google Play ID is duplicated in this Catalog.";
            }

            if (!string.IsNullOrWhiteSpace(entry.AppleAppStoreId) &&
                appleIds[entry.AppleAppStoreId.Trim()] > 1)
            {
                return "Apple App Store ID is duplicated in this Catalog.";
            }

            return string.Empty;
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
            public string Title { get; }
            public string Warning { get; }

            public ProductRowSnapshot(
                int entryIndex,
                string id,
                string googlePlayId,
                string appleAppStoreId,
                string summary,
                string tooltip,
                string title,
                string warning)
            {
                EntryIndex = entryIndex;
                Id = id ?? string.Empty;
                GooglePlayId = googlePlayId ?? string.Empty;
                AppleAppStoreId = appleAppStoreId ?? string.Empty;
                Summary = summary ?? string.Empty;
                Tooltip = tooltip ?? string.Empty;
                Title = title ?? string.Empty;
                Warning = warning ?? string.Empty;
            }
        }
    }
}
