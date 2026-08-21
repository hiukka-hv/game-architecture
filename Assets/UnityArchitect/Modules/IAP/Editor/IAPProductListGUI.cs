using System;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    internal sealed class IAPProductListGUI
    {
        private const float TypeWidth = 90f;
        private const float StoreIdsWidth = 170f;
        private const float FallbackWidth = 86f;
        private const float ColumnSpacing = 4f;
        private const float ElementPadding = 3f;
        private const float DetailIndent = 18f;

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
            DrawColumnHeader();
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

        private static void DrawColumnHeader()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(28f);
                GUILayout.Label("Product ID", EditorStyles.miniBoldLabel);
                GUILayout.Label(
                    "Type",
                    EditorStyles.miniBoldLabel,
                    GUILayout.Width(TypeWidth));
                GUILayout.Label(
                    "Store IDs",
                    EditorStyles.miniBoldLabel,
                    GUILayout.Width(StoreIdsWidth));
                GUILayout.Label(
                    "Fallback",
                    EditorStyles.miniBoldLabel,
                    GUILayout.Width(FallbackWidth));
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

            height += ElementPadding;
            height += (line + spacing) * 4f;
            height += line + spacing;

            SerializedProperty fallbackTitle =
                entry.FindPropertyRelative("fallbackTitle");
            if (fallbackTitle.isExpanded)
            {
                height += (line + spacing) * 4f;
            }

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
                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("id"),
                    "Product ID",
                    line,
                    spacing);
                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("productType"),
                    "Product Type",
                    line,
                    spacing);
                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("googlePlayId"),
                    "Google Play ID",
                    line,
                    spacing);
                DrawPropertyLine(
                    ref y,
                    detailX,
                    detailWidth,
                    entry.FindPropertyRelative("appleAppStoreId"),
                    "Apple App Store ID",
                    line,
                    spacing);

                SerializedProperty fallbackTitle =
                    entry.FindPropertyRelative("fallbackTitle");
                var fallbackRect =
                    new Rect(detailX, y, detailWidth, line);
                fallbackTitle.isExpanded = EditorGUI.Foldout(
                    fallbackRect,
                    fallbackTitle.isExpanded,
                    "Offline Fallback",
                    true);
                y += line + spacing;

                if (fallbackTitle.isExpanded)
                {
                    float fallbackX = detailX + DetailIndent;
                    float fallbackWidth =
                        Mathf.Max(1f, detailWidth - DetailIndent);
                    DrawPropertyLine(
                        ref y,
                        fallbackX,
                        fallbackWidth,
                        fallbackTitle,
                        "Title",
                        line,
                        spacing);
                    DrawPropertyLine(
                        ref y,
                        fallbackX,
                        fallbackWidth,
                        entry.FindPropertyRelative(
                            "fallbackDescription"),
                        "Description",
                        line,
                        spacing);
                    DrawPropertyLine(
                        ref y,
                        fallbackX,
                        fallbackWidth,
                        entry.FindPropertyRelative("fallbackPrice"),
                        "Price",
                        line,
                        spacing);
                    DrawPropertyLine(
                        ref y,
                        fallbackX,
                        fallbackWidth,
                        entry.FindPropertyRelative(
                            "fallbackCurrencyCode"),
                        "Currency",
                        line,
                        spacing);
                }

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
            float fixedWidth =
                TypeWidth + StoreIdsWidth + FallbackWidth +
                ColumnSpacing * 3f;
            float productWidth = Mathf.Max(80f, rect.width - fixedWidth);

            var productRect =
                new Rect(rect.x, rect.y, productWidth, rect.height);
            entry.isExpanded = EditorGUI.Foldout(
                productRect,
                entry.isExpanded,
                new GUIContent(
                    string.IsNullOrWhiteSpace(id) ? "<missing id>" : id,
                    "Expand this Product. Drag its handle to reorder."),
                true);

            float x = productRect.xMax + ColumnSpacing;
            SerializedProperty type =
                entry.FindPropertyRelative("productType");
            EditorGUI.LabelField(
                new Rect(x, rect.y, TypeWidth, rect.height),
                type.enumDisplayNames[type.enumValueIndex]);

            x += TypeWidth + ColumnSpacing;
            string google =
                entry.FindPropertyRelative("googlePlayId").stringValue;
            string apple =
                entry.FindPropertyRelative("appleAppStoreId").stringValue;
            EditorGUI.LabelField(
                new Rect(x, rect.y, StoreIdsWidth, rect.height),
                BuildStoreSummary(google, apple),
                EditorStyles.miniLabel);

            x += StoreIdsWidth + ColumnSpacing;
            double price =
                entry.FindPropertyRelative("fallbackPrice").doubleValue;
            string currency = entry
                .FindPropertyRelative("fallbackCurrencyCode").stringValue;
            EditorGUI.LabelField(
                new Rect(x, rect.y, FallbackWidth, rect.height),
                $"{price:0.##} {currency}",
                EditorStyles.miniLabel);
        }

        private static void DrawPropertyLine(
            ref float y,
            float x,
            float width,
            SerializedProperty property,
            string label,
            float line,
            float spacing)
        {
            EditorGUI.PropertyField(
                new Rect(x, y, width, line),
                property,
                new GUIContent(label));
            y += line + spacing;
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

        private static string BuildStoreSummary(
            string google,
            string apple)
        {
            bool hasGoogle = !string.IsNullOrWhiteSpace(google);
            bool hasApple = !string.IsNullOrWhiteSpace(apple);

            if (hasGoogle && hasApple)
            {
                return string.Equals(
                    google,
                    apple,
                    StringComparison.Ordinal)
                        ? google
                        : "Google + Apple";
            }

            if (hasGoogle)
            {
                return "Google only";
            }

            if (hasApple)
            {
                return "Apple only";
            }

            return "App ID fallback";
        }
    }
}
