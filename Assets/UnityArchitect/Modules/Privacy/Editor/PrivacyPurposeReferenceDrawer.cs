using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    [CustomPropertyDrawer(typeof(PrivacyPurposeReference))]
    public sealed partial class PrivacyPurposeReferenceDrawer : PropertyDrawer
    {
        private const string MissingCatalogIssue =
            "The assigned privacy purpose needs a catalog before it can be validated.";
        private sealed class OptionSnapshot
        {
            public OptionRow[] Rows;
            public HashSet<string> IdSet;
            public HashSet<string> AmbiguousIds;
        }

        private sealed class OptionRow
        {
            public string Id;
            public GUIContent Primary;
            public GUIContent Secondary;
            public GUIContent Badge;
            public bool IsSelectable;
        }

        private static readonly Dictionary<int, OptionSnapshot> Snapshots =
            new Dictionary<int, OptionSnapshot>();
        private static readonly Dictionary<int, int> PendingGenerations =
            new Dictionary<int, int>();
        private static readonly Dictionary<int, PrivacyConsentCatalog> PendingCatalogs =
            new Dictionary<int, PrivacyConsentCatalog>();
        private static readonly List<int> PendingBuffer = new List<int>();
        private static bool _buildsScheduled;
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "PrivacyPurposeReference serialization is invalid.");

        private readonly GUIContent _catalogLabel = new GUIContent();
        private readonly GUIContent _purposeLabel = new GUIContent(
            "Purpose",
            "Stable privacy purpose ID stored in this reference.");
        private readonly GUIContent _selectorContent = new GUIContent();
        private readonly GUIContent _messageContent = new GUIContent();
        private string _sourceLabelText;
        private string _sourceLabelTooltip;
        private string _issueValue;
        private string _issueCatalogName;
        private bool _issueWasAmbiguous;
        private string _issueMessage;
        private static int _generation;

        internal static int SnapshotBuildCount { get; private set; }

        static PrivacyPurposeReferenceDrawer()
        {
            EditorApplication.projectChanged += InvalidateAll;
            Undo.undoRedoPerformed += InvalidateAll;
            Undo.postprocessModifications += OnPostprocessModifications;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            using (var contentScope =
                   new EditorUiProperty.ContentScope(position))
            {
                Rect contentPosition = contentScope.Position;
                SerializedProperty catalogProperty =
                    property.FindPropertyRelative("catalog");
                SerializedProperty purposeProperty =
                    property.FindPropertyRelative("purposeId");

                if (catalogProperty == null || purposeProperty == null)
                {
                    EditorGUI.HelpBox(contentPosition, SchemaErrorContent.text, MessageType.Error);
                    EditorGUI.EndProperty();
                    return;
                }

                float line = EditorGUIUtility.singleLineHeight;
                float spacing = EditorGUIUtility.standardVerticalSpacing;
                float labelWidth = EditorGUIUtility.labelWidth;
                bool catalogMixed =
                    catalogProperty.hasMultipleDifferentValues;
                bool purposeMixed =
                    purposeProperty.hasMultipleDifferentValues;
                PrivacyConsentCatalog catalog = catalogMixed
                    ? null
                    : catalogProperty.objectReferenceValue as
                        PrivacyConsentCatalog;
                OptionSnapshot snapshot = null;
                bool snapshotReady = catalog != null &&
                                     TryGetSnapshot(catalog, out snapshot);
                string current = purposeMixed
                    ? string.Empty
                    : purposeProperty.stringValue ?? string.Empty;
                bool missing = snapshotReady && current.Length > 0 &&
                               !snapshot.IdSet.Contains(current);
                bool ambiguous = snapshotReady && current.Length > 0 &&
                                 snapshot.AmbiguousIds.Contains(current);
                bool catalogMissing = !catalogMixed && catalog == null &&
                                      current.Length > 0;
                string issue = catalogMissing
                    ? MissingCatalogIssue
                    : missing || ambiguous
                        ? GetIssueMessage(catalog, current, ambiguous)
                        : string.Empty;
                EditorUiProperty.UpdateContent(_messageContent, issue);
                float messageHeight = string.IsNullOrEmpty(issue)
                    ? 0f
                    : EditorUiProperty.GetHelpBoxHeight(_messageContent, contentPosition.width);

                EditorUiProperty.Layout catalogLayout =
                    EditorUiProperty.CalculateLayout(contentPosition, line, labelWidth, false, 0f);
                Rect purposePosition = new Rect(
                    contentPosition.x,
                    catalogLayout.Bounds.yMax + spacing,
                    contentPosition.width,
                    0f);
                EditorUiProperty.Layout purposeLayout =
                    EditorUiProperty.CalculateLayout(purposePosition, line, labelWidth, false, 0f, messageHeight);

                UpdateCatalogLabel(label);
                using (EditorUiProperty.AuthoringBusyScope())
                {
                    EditorGUI.LabelField(catalogLayout.Label, _catalogLabel);
                    EditorGUI.PropertyField(catalogLayout.Control, catalogProperty, GUIContent.none);

                    EditorGUI.LabelField(purposeLayout.Label, _purposeLabel);
                    EditorUiProperty.SelectorState state =
                        purposeMixed || catalogMixed
                            ? EditorUiProperty.SelectorState.Mixed
                            : catalog == null
                                ? current.Length == 0
                                    ? EditorUiProperty.SelectorState.Empty
                                    : EditorUiProperty.SelectorState.Error
                                : !snapshotReady
                                    ? EditorUiProperty.SelectorState.Loading
                                    : ambiguous
                                        ? EditorUiProperty.SelectorState.Ambiguous
                                        : missing
                                            ? EditorUiProperty.SelectorState.Missing
                                            : current.Length == 0
                                                ? EditorUiProperty.SelectorState.Empty
                                                : EditorUiProperty.SelectorState.Normal;
                    string tooltip = !string.IsNullOrEmpty(issue)
                        ? issue
                        : catalog == null
                            ? "Assign a privacy catalog before selecting a purpose."
                            : !snapshotReady
                                ? "Privacy purposes are loading."
                                : current;
                    EditorUiProperty.UpdateSelectorContent(
                        _selectorContent,
                        current,
                        catalog == null ? "Assign catalog first" : "None",
                        state,
                        tooltip);

                    bool canSelect = catalog != null &&
                                     !catalogMixed &&
                                     snapshotReady;
                    if (EditorUiProperty.DrawSelector(purposeLayout.Control, _selectorContent, state, canSelect))
                    {
                        UnityEngine.Object[] targets =
                            property.serializedObject.targetObjects;
                        string propertyPath = purposeProperty.propertyPath;
                        PopupWindow.Show(
                            purposeLayout.Control,
                            new PurposePicker(
                                snapshot,
                                current,
                                selected => ApplySelection(
                                    targets,
                                    propertyPath,
                                    selected)));
                    }
                }

                if (!string.IsNullOrEmpty(issue))
                {
                    EditorGUI.HelpBox(purposeLayout.Message, issue, MessageType.Warning);
                }
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            SerializedProperty catalogProperty =
                property.FindPropertyRelative("catalog");
            SerializedProperty purposeProperty =
                property.FindPropertyRelative("purposeId");
            float line = EditorGUIUtility.singleLineHeight;
            if (catalogProperty == null || purposeProperty == null)
            {
                return EditorUiProperty.GetHelpBoxHeight(SchemaErrorContent, EditorUiProperty.GetCurrentContentWidth());
            }

            PrivacyConsentCatalog catalog =
                catalogProperty.hasMultipleDifferentValues
                    ? null
                    : catalogProperty.objectReferenceValue as
                        PrivacyConsentCatalog;
            string current = purposeProperty.hasMultipleDifferentValues
                ? string.Empty
                : purposeProperty.stringValue ?? string.Empty;
            OptionSnapshot snapshot = null;
            bool snapshotReady = catalog != null &&
                                 TryGetSnapshot(catalog, out snapshot);
            bool missing = snapshot != null && current.Length > 0 &&
                           !snapshot.IdSet.Contains(current);
            bool ambiguous = snapshotReady && current.Length > 0 &&
                             snapshot.AmbiguousIds.Contains(current);
            bool catalogMissing = !catalogProperty.hasMultipleDifferentValues &&
                                  catalog == null && current.Length > 0;
            string issue = catalogMissing
                ? MissingCatalogIssue
                : missing || ambiguous
                    ? GetIssueMessage(catalog, current, ambiguous)
                    : string.Empty;
            EditorUiProperty.UpdateContent(_messageContent, issue);
            float width = EditorUiProperty.GetCurrentContentWidth();
            float messageHeight = string.IsNullOrEmpty(issue)
                ? 0f
                : EditorUiProperty.GetHelpBoxHeight(_messageContent, width);
            return GetHeightForWidth(width, messageHeight);
        }

        internal static float GetHeightForWidth(float width, float messageHeight)
        {
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float labelWidth = EditorGUIUtility.labelWidth;
            float catalogHeight = EditorUiProperty.GetHeight(width, line, labelWidth, false, 0f);
            float purposeHeight = EditorUiProperty.GetHeight(
                width,
                line,
                labelWidth,
                false,
                0f,
                Mathf.Max(0f, messageHeight));
            return catalogHeight + spacing + purposeHeight;
        }
    }
}
