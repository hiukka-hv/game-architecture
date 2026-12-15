using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    internal sealed partial class IAPProductListGUI
    {
        private void DrawSelectedProduct()
        {
            using (EditorUiPage.Card(null, DetailOptions))
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                if (_selectedIndex < 0 || _selectedIndex >= _entries.arraySize)
                {
                    EditorUiPage.Hint(_selectionMessage);
                    return;
                }

                SerializedProperty entry = _entries.GetArrayElementAtIndex(_selectedIndex);
                SerializedProperty id = entry.FindPropertyRelative("id");
                DrawSelectedHeader(id);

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
                DrawStoreMapping(entry, id.stringValue);
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawOfflineFallback(entry);
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedHeader(SerializedProperty id)
        {
            using (EditorUiPage.Card("Selected Product"))
            {
                if (EditorGUIUtility.currentViewWidth < NarrowLayoutWidth)
                {
                    DrawSelectedId(id);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawSelectedActions(true);
                    }

                    return;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawSelectedId(id);
                    DrawSelectedActions(false);
                }
            }
        }

        private void DrawStoreMapping(SerializedProperty entry, string productId)
        {
            _showStoreMapping = EditorGUILayout.Foldout(_showStoreMapping, "Store Mapping", true);

            if (!_showStoreMapping)
            {
                return;
            }

            DrawStoreIdField(
                entry.FindPropertyRelative("googlePlayId"),
                GooglePlayIdContent,
                productId,
                GooglePlayIdControl);
            DrawStoreIdField(
                entry.FindPropertyRelative("appleAppStoreId"),
                AppleAppStoreIdContent,
                productId,
                AppleAppStoreIdControl);
        }

        private void DrawOfflineFallback(SerializedProperty entry)
        {
            _showFallback = EditorGUILayout.Foldout(_showFallback, "Offline Fallback", true);

            if (!_showFallback)
            {
                return;
            }

            using (EditorUiPage.Card("Offline Fallback"))
            {
                EditorGUILayout.LabelField("Shown until localized store metadata is available.", EditorUiStyles.Subtitle);
                EditorUiLayout.DrawFocusedTextPropertyField(
                    entry.FindPropertyRelative("fallbackTitle"),
                    TitleContent,
                    FallbackTitleControl);
                EditorUiLayout.DrawFocusedTextAreaPropertyField(
                    entry.FindPropertyRelative("fallbackDescription"),
                    DescriptionContent,
                    FallbackDescriptionControl,
                    FallbackDescriptionHeight);

                SerializedProperty fallbackPrice = entry.FindPropertyRelative("fallbackPrice");
                double previousFallbackPrice = fallbackPrice.doubleValue;
                EditorUiLayout.DrawFocusedDoublePropertyField(fallbackPrice, PriceContent, FallbackPriceControl);

                if (!fallbackPrice.doubleValue.Equals(previousFallbackPrice))
                {
                    fallbackPrice.doubleValue = Math.Max(0d, fallbackPrice.doubleValue);
                }

                EditorUiLayout.DrawFocusedTextPropertyField(
                    entry.FindPropertyRelative("fallbackCurrencyCode"),
                    CurrencyContent,
                    FallbackCurrencyControl);
            }
        }

        private void DrawSelectedId(SerializedProperty id)
        {
            if (_isRenaming)
            {
                _renamedId = EditorUiLayout.DrawFocusedTextField(ProductIdContent, _renamedId, ProductIdControl);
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

            SerializedProperty idProperty = _entries.GetArrayElementAtIndex(_selectedIndex).FindPropertyRelative("id");
            string previousId = idProperty.stringValue;
            idProperty.stringValue = id;
            bool changed = ApplyEdits();
            CancelRename();
            if (changed)
            {
                // Packs and other assets name the product by id, so they follow the rename.
                IAPProjectAssets.RenameProductReferences(previousId, id);
            }

            return changed;
        }

        private static void DrawStoreIdField(
            SerializedProperty property,
            GUIContent label,
            string productId,
            string controlName)
        {
            EditorUiLayout.DrawFocusedTextPropertyField(property, label, controlName);

            if (!string.IsNullOrWhiteSpace(property.stringValue))
            {
                return;
            }

            string resolved = string.IsNullOrWhiteSpace(productId)
                ? "<missing Product ID>"
                : productId.Trim();
            EditorGUILayout.LabelField("Resolved ID", resolved, EditorStyles.miniLabel);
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
    }
}
