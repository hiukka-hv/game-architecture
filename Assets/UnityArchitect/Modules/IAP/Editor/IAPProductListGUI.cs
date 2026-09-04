using System;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    internal sealed class IAPProductListGUI
    {
        private const float ElementPadding = 3f;
        private const float DetailIndent = 18f;
        private const float SummaryContentIndent = 14f;
        private const float SummaryMetaMaxWidth = 220f;
        private const float SummaryMetaMinWidth = 100f;

        private IAPCatalog _catalog;
        private SerializedObject _serializedCatalog;
        private SerializedProperty _entries;
        private ReorderableList _productList;
        private string _search = string.Empty;
        private int _pendingRemoveIndex = -1;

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

            DrawToolbar(_entries);
            _productList.draggable = string.IsNullOrWhiteSpace(_search);
            _productList.DoLayoutList();
            RemovePendingProduct();

            if (_entries.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "The Catalog has no products. Add the first stable " +
                    "product ID to continue.",
                    MessageType.Warning);
            }

            bool changed =
                _serializedCatalog.ApplyModifiedProperties();

            if (changed)
            {
                EditorUtility.SetDirty(_catalog);
                IAPCatalogEditorUtility.Invalidate();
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
            _productList = _entries == null
                ? null
                : CreateProductList(_serializedCatalog, _entries);
            _pendingRemoveIndex = -1;
        }

        private ReorderableList CreateProductList(
            SerializedObject serializedCatalog,
            SerializedProperty entries)
        {
            var list = new ReorderableList(
                serializedCatalog,
                entries,
                true,
                false,
                false,
                false)
            {
                drawElementCallback = DrawProductElement,
                elementHeightCallback = GetProductElementHeight,
                drawNoneElementCallback = _ => { },
                showDefaultBackground = true
            };

            return list;
        }

        private void DrawToolbar(SerializedProperty entries)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(
                    $"Products ({entries.arraySize})",
                    EditorStyles.boldLabel,
                    GUILayout.Width(100f));
                GUILayout.FlexibleSpace();
                _search = GUILayout.TextField(
                    _search,
                    GUI.skin.FindStyle("ToolbarSearchTextField"),
                    GUILayout.MinWidth(120f),
                    GUILayout.MaxWidth(240f));

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button(
                            "Add",
                            EditorStyles.toolbarButton,
                            GUILayout.Width(46f)))
                    {
                        PopupWindow.Show(
                            GUILayoutUtility.GetLastRect(),
                            new IAPProductCreatePopup(_catalog));
                    }
                }
            }
        }

        private float GetProductElementHeight(int index)
        {
            if (_entries == null ||
                index < 0 ||
                index >= _entries.arraySize)
            {
                return 0f;
            }

            SerializedProperty entry =
                _entries.GetArrayElementAtIndex(index);
            string id = entry.FindPropertyRelative("id").stringValue;

            if (!MatchesSearch(id, entry))
            {
                return 0f;
            }

            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float height = line + ElementPadding * 2f;

            if (!entry.isExpanded)
            {
                return height;
            }

            height += ElementPadding + line + spacing;
            height += GetPropertyBlockHeight(
                entry,
                spacing,
                "id",
                "productType",
                "googlePlayId",
                "appleAppStoreId");
            height += ElementPadding + line + spacing;
            height += GetPropertyBlockHeight(
                entry,
                spacing,
                "fallbackTitle",
                "fallbackDescription",
                "fallbackPrice",
                "fallbackCurrencyCode");
            height += ElementPadding;
            height += line + ElementPadding;
            return height;
        }

        private void DrawProductElement(
            Rect rect,
            int index,
            bool isActive,
            bool isFocused)
        {
            if (_entries == null ||
                index < 0 ||
                index >= _entries.arraySize)
            {
                return;
            }

            SerializedProperty entry =
                _entries.GetArrayElementAtIndex(index);
            string id = entry.FindPropertyRelative("id").stringValue;

            if (!MatchesSearch(id, entry))
            {
                return;
            }

            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float y = rect.y + ElementPadding;
            Rect summaryRect = new Rect(rect.x, y, rect.width, line);

            DrawProductSummary(summaryRect, entry, id);

            if (!entry.isExpanded)
            {
                return;
            }

            y += line + ElementPadding;
            float detailX = rect.x + DetailIndent;
            float detailWidth = Mathf.Max(1f, rect.width - DetailIndent);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUI.LabelField(
                    new Rect(detailX, y, detailWidth, line),
                    "Product & Store Mapping",
                    EditorStyles.miniBoldLabel);
                y += line + spacing;

                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("id"),
                    "Product ID",
                    spacing);
                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("productType"),
                    "Product Type",
                    spacing);
                DrawStoreIdLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("googlePlayId"),
                    "Google Play ID",
                    id,
                    spacing);
                DrawStoreIdLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("appleAppStoreId"),
                    "Apple App Store ID",
                    id,
                    spacing);

                y += ElementPadding;
                EditorGUI.LabelField(
                    new Rect(detailX, y, detailWidth, line),
                    new GUIContent(
                        "Offline Fallback",
                        "Shown before localized store metadata is available."),
                    EditorStyles.miniBoldLabel);
                y += line + spacing;

                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("fallbackTitle"),
                    "Title",
                    spacing);
                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("fallbackDescription"),
                    "Description",
                    spacing);
                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("fallbackPrice"),
                    "Price",
                    spacing);
                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("fallbackCurrencyCode"),
                    "Currency",
                    spacing);

                y += ElementPadding;
                var removeRect = new Rect(
                    detailX + detailWidth - 72f,
                    y,
                    72f,
                    line);
                if (GUI.Button(removeRect, "Remove"))
                {
                    RequestRemoveProduct(index, id);
                }
            }
        }

        private static void DrawProductSummary(
            Rect rect,
            SerializedProperty entry,
            string id)
        {
            rect.x += SummaryContentIndent;
            rect.width = Mathf.Max(1f, rect.width - SummaryContentIndent);
            string meta = BuildProductSummary(entry);
            float metaWidth = Mathf.Clamp(
                rect.width * 0.42f,
                SummaryMetaMinWidth,
                SummaryMetaMaxWidth);
            float productWidth = Mathf.Max(
                80f,
                rect.width - metaWidth - ElementPadding);

            var productRect =
                new Rect(rect.x, rect.y, productWidth, rect.height);
            entry.isExpanded = EditorGUI.Foldout(
                productRect,
                entry.isExpanded,
                new GUIContent(
                    string.IsNullOrWhiteSpace(id) ? "<missing id>" : id,
                    "Expand this Product. Drag its handle to reorder."),
                true);

            EditorGUI.LabelField(
                new Rect(
                    productRect.xMax + ElementPadding,
                    rect.y,
                    metaWidth,
                    rect.height),
                new GUIContent(meta, meta),
                EditorStyles.miniLabel);
        }

        private static void DrawStoreIdLine(
            ref float y,
            float x,
            float width,
            SerializedProperty property,
            string label,
            string productId,
            float spacing)
        {
            float height = EditorGUI.GetPropertyHeight(property, true);
            var lineRect = new Rect(x, y, width, height);
            Rect valueRect = EditorGUI.PrefixLabel(
                lineRect,
                new GUIContent(
                    label,
                    "Leave blank to use the stable Product ID."));
            EditorGUI.PropertyField(
                valueRect,
                property,
                GUIContent.none,
                true);

            if (string.IsNullOrWhiteSpace(property.stringValue) &&
                Event.current.type == EventType.Repaint)
            {
                Color previous = GUI.color;
                GUI.color = EditorGUIUtility.isProSkin
                    ? new Color(0.72f, 0.72f, 0.72f, 0.72f)
                    : new Color(0.35f, 0.35f, 0.35f, 0.72f);
                EditorGUI.LabelField(
                    new Rect(
                        valueRect.x + 3f,
                        valueRect.y,
                        Mathf.Max(1f, valueRect.width - 6f),
                        valueRect.height),
                    "Uses Product ID: " +
                    (string.IsNullOrWhiteSpace(productId)
                        ? "<missing id>"
                        : productId),
                    EditorStyles.miniLabel);
                GUI.color = previous;
            }

            y += height + spacing;
        }

        private static void DrawPropertyLine(
            ref float y,
            float x,
            float width,
            SerializedProperty property,
            string label,
            float spacing)
        {
            GUIContent content = new GUIContent(label);
            float height = EditorGUI.GetPropertyHeight(
                property,
                content,
                true);
            EditorGUI.PropertyField(
                new Rect(x, y, width, height),
                property,
                content,
                true);
            y += height + spacing;
        }

        private static float GetPropertyBlockHeight(
            SerializedProperty entry,
            float spacing,
            params string[] propertyNames)
        {
            float height = 0f;

            for (int index = 0; index < propertyNames.Length; index++)
            {
                SerializedProperty property =
                    entry.FindPropertyRelative(propertyNames[index]);
                height += EditorGUI.GetPropertyHeight(property, true) + spacing;
            }

            return height;
        }

        private static string BuildProductSummary(SerializedProperty entry)
        {
            SerializedProperty type =
                entry.FindPropertyRelative("productType");
            double price =
                entry.FindPropertyRelative("fallbackPrice").doubleValue;
            string currency = entry
                .FindPropertyRelative("fallbackCurrencyCode").stringValue;
            string fallback = string.IsNullOrWhiteSpace(currency)
                ? $"{price:0.##}"
                : $"{price:0.##} {currency.Trim().ToUpperInvariant()}";

            return $"{type.enumDisplayNames[type.enumValueIndex]}  •  " +
                   fallback;
        }

        private void RequestRemoveProduct(int index, string id)
        {
            if (EditorUtility.DisplayDialog(
                    "Remove IAP Product",
                    $"Remove product '{id}' from this Catalog?",
                    "Remove",
                    "Cancel"))
            {
                _pendingRemoveIndex = index;
            }
        }

        private void RemovePendingProduct()
        {
            if (_pendingRemoveIndex < 0 ||
                _pendingRemoveIndex >= _entries.arraySize)
            {
                _pendingRemoveIndex = -1;
                return;
            }

            Undo.RecordObject(_catalog, "Remove IAP Product");
            _entries.DeleteArrayElementAtIndex(_pendingRemoveIndex);
            _pendingRemoveIndex = -1;
        }

        private bool MatchesSearch(
            string id,
            SerializedProperty entry)
        {
            if (string.IsNullOrWhiteSpace(_search))
            {
                return true;
            }

            string query = _search.Trim();
            return Contains(id, query) ||
                   Contains(
                       entry.FindPropertyRelative("googlePlayId")
                           .stringValue,
                       query) ||
                   Contains(
                       entry.FindPropertyRelative("appleAppStoreId")
                           .stringValue,
                       query);
        }

        private static bool Contains(string value, string query)
        {
            return !string.IsNullOrEmpty(value) &&
                   value.IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

    }
}
