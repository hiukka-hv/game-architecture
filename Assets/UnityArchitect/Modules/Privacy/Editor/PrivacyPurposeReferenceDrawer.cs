using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    [CustomPropertyDrawer(typeof(PrivacyPurposeReference))]
    public sealed class PrivacyPurposeReferenceDrawer : PropertyDrawer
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

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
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
                    EditorGUI.HelpBox(
                        contentPosition,
                        SchemaErrorContent.text,
                        MessageType.Error);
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
                EditorUiProperty.UpdateContent(
                    _messageContent,
                    issue);
                float messageHeight = string.IsNullOrEmpty(issue)
                    ? 0f
                    : EditorUiProperty.GetHelpBoxHeight(
                        _messageContent,
                        contentPosition.width);

                EditorUiProperty.Layout catalogLayout =
                    EditorUiProperty.CalculateLayout(
                        contentPosition,
                        line,
                        labelWidth,
                        false,
                        0f);
                Rect purposePosition = new Rect(
                    contentPosition.x,
                    catalogLayout.Bounds.yMax + spacing,
                    contentPosition.width,
                    0f);
                EditorUiProperty.Layout purposeLayout =
                    EditorUiProperty.CalculateLayout(
                        purposePosition,
                        line,
                        labelWidth,
                        false,
                        0f,
                        messageHeight);

                UpdateCatalogLabel(label);
                using (EditorUiProperty.AuthoringBusyScope())
                {
                    EditorGUI.LabelField(
                        catalogLayout.Label,
                        _catalogLabel);
                    EditorGUI.PropertyField(
                        catalogLayout.Control,
                        catalogProperty,
                        GUIContent.none);

                    EditorGUI.LabelField(
                        purposeLayout.Label,
                        _purposeLabel);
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
                    if (EditorUiProperty.DrawSelector(
                            purposeLayout.Control,
                            _selectorContent,
                            state,
                            canSelect))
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
                    EditorGUI.HelpBox(
                        purposeLayout.Message,
                        issue,
                        MessageType.Warning);
                }
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty catalogProperty =
                property.FindPropertyRelative("catalog");
            SerializedProperty purposeProperty =
                property.FindPropertyRelative("purposeId");
            float line = EditorGUIUtility.singleLineHeight;
            if (catalogProperty == null || purposeProperty == null)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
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
                : EditorUiProperty.GetHelpBoxHeight(
                    _messageContent,
                    width);
            return GetHeightForWidth(
                width,
                messageHeight);
        }

        internal static float GetHeightForWidth(
            float width,
            float messageHeight)
        {
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float labelWidth = EditorGUIUtility.labelWidth;
            float catalogHeight = EditorUiProperty.GetHeight(
                width,
                line,
                labelWidth,
                false,
                0f);
            float purposeHeight = EditorUiProperty.GetHeight(
                width,
                line,
                labelWidth,
                false,
                0f,
                Mathf.Max(0f, messageHeight));
            return catalogHeight + spacing + purposeHeight;
        }

        private static bool TryGetSnapshot(
            PrivacyConsentCatalog catalog,
            out OptionSnapshot snapshot)
        {
            if (catalog == null)
            {
                snapshot = null;
                return false;
            }

            int instanceId = catalog.GetInstanceID();
            if (Snapshots.TryGetValue(instanceId, out snapshot))
            {
                return true;
            }

            ScheduleBuild(catalog, instanceId, _generation);
            return false;
        }

        internal static bool IsCachedPurposeAmbiguous(
            PrivacyConsentCatalog catalog,
            string purposeId)
        {
            return TryGetSnapshot(catalog, out OptionSnapshot snapshot) &&
                   snapshot.AmbiguousIds.Contains(purposeId ?? string.Empty);
        }

        private static void ScheduleBuild(
            PrivacyConsentCatalog catalog,
            int instanceId,
            int generation)
        {
            if (PendingGenerations.TryGetValue(
                    instanceId,
                    out int pendingGeneration) &&
                pendingGeneration == generation)
            {
                return;
            }

            PendingGenerations[instanceId] = generation;
            PendingCatalogs[instanceId] = catalog;

            if (!_buildsScheduled)
            {
                _buildsScheduled = true;
                EditorApplication.delayCall += RunPendingBuilds;
            }
        }

        // Builds outside OnGUI so a large catalog never stalls a layout pass; also the test seam, because
        // delayCall does not run while an Edit Mode UnityTest is executing.
        internal static void RunPendingBuilds()
        {
            _buildsScheduled = false;
            PendingBuffer.Clear();
            PendingBuffer.AddRange(PendingGenerations.Keys);
            bool built = false;

            for (int index = 0; index < PendingBuffer.Count; index++)
            {
                int instanceId = PendingBuffer[index];
                int generation = PendingGenerations[instanceId];
                PendingCatalogs.TryGetValue(instanceId, out PrivacyConsentCatalog catalog);
                PendingGenerations.Remove(instanceId);
                PendingCatalogs.Remove(instanceId);
                if (catalog == null || generation != _generation)
                {
                    continue;
                }

                Snapshots[instanceId] = BuildSnapshot(catalog);
                built = true;
            }

            if (built)
            {
                InternalEditorUtility.RepaintAllViews();
            }
        }

        private static OptionSnapshot BuildSnapshot(
            PrivacyConsentCatalog catalog)
        {
            IReadOnlyList<PrivacyConsentEntry> purposes = catalog.Purposes;
            SnapshotBuildCount++;
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int index = 0; index < purposes.Count; index++)
            {
                string id = purposes[index]?.Id ?? string.Empty;
                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                counts.TryGetValue(id, out int count);
                counts[id] = count + 1;
            }

            var rows = new OptionRow[purposes.Count];
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var ambiguousIds = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < purposes.Count; index++)
            {
                string id = purposes[index]?.Id ?? string.Empty;
                bool invalid = string.IsNullOrWhiteSpace(id);
                bool ambiguous = !invalid && counts[id] > 1;
                if (!invalid)
                {
                    ids.Add(id);
                }
                if (ambiguous)
                {
                    ambiguousIds.Add(id);
                }

                string tooltip = invalid
                    ? "This catalog entry has no stable purpose ID."
                    : ambiguous
                        ? $"Purpose ID '{id}' occurs more than once."
                        : id;
                rows[index] = new OptionRow
                {
                    Id = id,
                    Primary = new GUIContent(
                        invalid ? "Invalid purpose" : id,
                        tooltip),
                    Secondary = new GUIContent(
                        ambiguous
                            ? "Duplicate ID"
                            : invalid
                                ? "Stable ID required"
                                : "Privacy purpose",
                        tooltip),
                    Badge = ambiguous || invalid
                        ? new GUIContent("Error", tooltip)
                        : null,
                    IsSelectable = !invalid && !ambiguous
                };
            }

            return new OptionSnapshot
            {
                Rows = rows,
                IdSet = ids,
                AmbiguousIds = ambiguousIds
            };
        }

        private void UpdateCatalogLabel(GUIContent label)
        {
            string text = label?.text ?? string.Empty;
            string tooltip = label?.tooltip ?? string.Empty;
            if (string.Equals(text, _sourceLabelText, StringComparison.Ordinal) &&
                string.Equals(
                    tooltip,
                    _sourceLabelTooltip,
                    StringComparison.Ordinal))
            {
                return;
            }

            _sourceLabelText = text;
            _sourceLabelTooltip = tooltip;
            EditorUiProperty.UpdateContent(
                _catalogLabel,
                string.IsNullOrEmpty(text) ? "Catalog" : text + " Catalog",
                tooltip);
        }

        private string GetIssueMessage(
            PrivacyConsentCatalog catalog,
            string value,
            bool ambiguous)
        {
            string catalogName = catalog == null ? string.Empty : catalog.name;
            if (string.Equals(_issueValue, value, StringComparison.Ordinal) &&
                string.Equals(
                    _issueCatalogName,
                    catalogName,
                    StringComparison.Ordinal) &&
                _issueWasAmbiguous == ambiguous)
            {
                return _issueMessage;
            }

            _issueValue = value;
            _issueCatalogName = catalogName;
            _issueWasAmbiguous = ambiguous;
            _issueMessage = ambiguous
                ? $"Purpose '{value}' occurs more than once in catalog " +
                  $"'{catalogName}' and is ambiguous."
                : $"Purpose '{value}' is not in catalog '{catalogName}'.";
            return _issueMessage;
        }

        private sealed class PurposePicker : PopupWindowContent
        {
            private static readonly GUIContent NoneContent = new GUIContent(
                "None",
                "Clear the optional privacy purpose reference.");

            private readonly OptionSnapshot _snapshot;
            private readonly string _current;
            private readonly Action<string> _onSelected;
            private readonly EditorUiList.SearchFilter<OptionRow> _filter;
            private string _search = string.Empty;
            private Vector2 _scroll;

            public PurposePicker(
                OptionSnapshot snapshot,
                string current,
                Action<string> onSelected)
            {
                _snapshot = snapshot ??
                    throw new ArgumentNullException(nameof(snapshot));
                _current = current ?? string.Empty;
                _onSelected = onSelected ??
                    throw new ArgumentNullException(nameof(onSelected));
                _filter = new EditorUiList.SearchFilter<OptionRow>(Matches);
            }

            public override Vector2 GetWindowSize()
            {
                return new Vector2(410f, 430f);
            }

            public override void OnGUI(Rect rect)
            {
                Event currentEvent = Event.current;
                if (currentEvent.type == EventType.KeyDown &&
                    currentEvent.keyCode == KeyCode.Escape)
                {
                    editorWindow.Close();
                    currentEvent.Use();
                    return;
                }

                EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);
                EditorUiLayout.DrawSectionHeader(
                    "Privacy Purpose",
                    "Choose a stable purpose ID.");
                using (EditorUiProperty.AuthoringBusyScope())
                {
                    _search = EditorGUILayout.TextField(
                        _search,
                        EditorStyles.toolbarSearchField);
                    _scroll = EditorGUILayout.BeginScrollView(_scroll);

                    if (EditorUiList.SelectableRow(
                            NoneContent,
                            null,
                            null,
                            _current.Length == 0))
                    {
                        Select(string.Empty);
                    }

                    IReadOnlyList<int> visible =
                        _filter.GetVisibleIndices(_snapshot.Rows, _search);
                    for (int index = 0; index < visible.Count; index++)
                    {
                        OptionRow row = _snapshot.Rows[visible[index]];
                        if (EditorUiList.SelectableRow(
                                row.Primary,
                                row.Secondary,
                                row.Badge,
                                string.Equals(
                                    _current,
                                    row.Id,
                                    StringComparison.Ordinal),
                                row.IsSelectable))
                        {
                            Select(row.Id);
                        }
                    }

                    if (visible.Count == 0)
                    {
                        EditorGUILayout.HelpBox(
                            "No privacy purpose matches this search.",
                            MessageType.Info);
                    }
                    EditorGUILayout.EndScrollView();
                }
            }

            private static bool Matches(OptionRow row, string search)
            {
                return row != null &&
                       (row.Primary.text.IndexOf(
                            search,
                            StringComparison.OrdinalIgnoreCase) >= 0 ||
                        row.Secondary.text.IndexOf(
                            search,
                            StringComparison.OrdinalIgnoreCase) >= 0);
            }

            private void Select(string value)
            {
                if (IsAuthoringBusy())
                {
                    return;
                }

                _onSelected(value);
                editorWindow.Close();
                GUIUtility.ExitGUI();
            }

            private static bool IsAuthoringBusy() =>
                EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating;
        }

        private static void ApplySelection(
            UnityEngine.Object[] targets,
            string propertyPath,
            string selected)
        {
            EditorUiProperty.ApplyStringToTargets(
                targets,
                propertyPath,
                selected,
                "Select Privacy Purpose");
        }

        private static UndoPropertyModification[] OnPostprocessModifications(
            UndoPropertyModification[] modifications)
        {
            if (modifications == null)
            {
                return modifications;
            }

            bool invalidated = false;
            for (int index = 0; index < modifications.Length; index++)
            {
                if (modifications[index].currentValue?.target is
                    PrivacyConsentCatalog catalog)
                {
                    if (!invalidated)
                    {
                        _generation++;
                        invalidated = true;
                    }
                    int instanceId = catalog.GetInstanceID();
                    Snapshots.Remove(instanceId);
                    PendingGenerations.Remove(instanceId);
                }
            }

            if (invalidated)
            {
                InternalEditorUtility.RepaintAllViews();
            }

            return modifications;
        }

        private static void InvalidateAll()
        {
            _generation++;
            Snapshots.Clear();
            PendingGenerations.Clear();
            PendingCatalogs.Clear();
            InternalEditorUtility.RepaintAllViews();
        }
    }
}
