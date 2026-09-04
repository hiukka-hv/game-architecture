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
        private List<string> _validationMessages = new List<string>();

        private void OnEnable()
        {
            RefreshValidation();
        }

        public override void OnInspectorGUI()
        {
            EditorGUILayout.LabelField(
                "IAP Product Catalog",
                EditorStyles.largeLabel);
            EditorGUILayout.HelpBox(
                "Edit products in IAP Manager so Catalog, fulfillment and " +
                "verification stay visible in one workflow.",
                MessageType.Info);

            IAPCatalog catalog = (IAPCatalog)target;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    $"Products: {catalog.Entries.Count}",
                    EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                if (GUILayout.Button(
                        "Open IAP Manager",
                        GUILayout.Width(128f)))
                {
                    IAPManagerWindow.Open(catalog);
                }
            }

            EditorGUILayout.Space(4f);
            DrawValidation();

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Validate", GUILayout.Width(72f)))
                {
                    RefreshValidation();
                }
            }
        }

        private void RefreshValidation()
        {
            IAPCatalogEditorUtility.Invalidate();
            _validationMessages = IAPCatalogEditorUtility.ValidateCatalog(
                (IAPCatalog)target);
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
                new GUIContent(
                    "Use Product ID For Stores",
                    "Keep store IDs empty and resolve them to Product ID."),
                _useProductIdForStores);

            if (_useProductIdForStores)
            {
                string resolvedId = string.IsNullOrWhiteSpace(_productId)
                    ? "<enter Product ID>"
                    : _productId.Trim();
                EditorGUILayout.LabelField(
                    new GUIContent("Google Play ID"),
                    "Uses Product ID: " + resolvedId);
                EditorGUILayout.LabelField(
                    new GUIContent("Apple App Store ID"),
                    "Uses Product ID: " + resolvedId);
            }
            else
            {
                DrawStoreIdField(
                    "Google Play ID",
                    ref _googlePlayId,
                    _productId);
                DrawStoreIdField(
                    "Apple App Store ID",
                    ref _appleAppStoreId,
                    _productId);
            }

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Offline Fallback",
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Shown in the Editor or while localized store metadata " +
                    "is unavailable.",
                    EditorStyles.wordWrappedMiniLabel);
                _fallbackTitle = EditorGUILayout.TextField(
                    new GUIContent("Title"),
                    _fallbackTitle);
                EditorGUILayout.LabelField("Description");
                _fallbackDescription = EditorGUILayout.TextArea(
                    _fallbackDescription,
                    GUILayout.Height(54f));
                _fallbackPrice = EditorGUILayout.DoubleField(
                    new GUIContent("Price"),
                    _fallbackPrice);
                _fallbackCurrencyCode = EditorGUILayout.TextField(
                    new GUIContent("ISO Currency"),
                    _fallbackCurrencyCode);
            }

            if (!string.IsNullOrWhiteSpace(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);
            }

            GUILayout.FlexibleSpace();

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Cancel", GUILayout.Width(72f)))
                {
                    editorWindow.Close();
                }

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           string.IsNullOrWhiteSpace(_productId)))
                {
                    if (GUILayout.Button(
                            "Create Product",
                            GUILayout.Width(104f)))
                    {
                        TryCreateProduct();
                    }
                }
            }
        }

        private static void DrawStoreIdField(
            string label,
            ref string value,
            string productId)
        {
            Rect lineRect = EditorGUILayout.GetControlRect();
            Rect valueRect = EditorGUI.PrefixLabel(
                lineRect,
                new GUIContent(
                    label,
                    "Leave blank to use the stable Product ID."));
            value = EditorGUI.TextField(valueRect, value);

            if (string.IsNullOrWhiteSpace(value) &&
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
                        ? "<enter Product ID>"
                        : productId.Trim()),
                    EditorStyles.miniLabel);
                GUI.color = previous;
            }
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
