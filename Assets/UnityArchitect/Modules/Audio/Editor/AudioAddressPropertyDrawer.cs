using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    [CustomPropertyDrawer(typeof(AudioAddressAttribute))]
    public sealed class AudioAddressPropertyDrawer : PropertyDrawer
    {
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "AudioAddress can only be used on a string field.");

        private readonly GUIContent _selectorContent = new GUIContent();
        private readonly GUIContent _warningContent = new GUIContent();
        private string _warningAddress = string.Empty;
        private int _warningKind;
        private int _warningMatchCount;
        private string _warningMessage = string.Empty;
        private AudioEntryInfo[] _tooltipEntries;
        private string _tooltipAddress = string.Empty;
        private string _tooltip = string.Empty;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var contentScope = new EditorUiProperty.ContentScope(position);
            try
            {
                Rect contentPosition = contentScope.Position;
                if (property.propertyType != SerializedPropertyType.String)
                {
                    EditorGUI.HelpBox(
                        contentPosition,
                        SchemaErrorContent.text,
                        MessageType.Error);
                    return;
                }

                bool cacheReady =
                    AudioAddressableEditorUtility.TryGetCachedEntries(
                        out AudioEntryInfo[] entries);
                bool hasMixedValues = property.hasMultipleDifferentValues;
                string currentAddress = hasMixedValues
                    ? string.Empty
                    : property.stringValue;
                int matchCount = cacheReady && !hasMixedValues
                    ? AudioAddressableEditorUtility
                        .GetCachedEntryMatchCount(currentAddress)
                    : 0;
                bool missing = cacheReady &&
                               !hasMixedValues &&
                               !string.IsNullOrEmpty(currentAddress) &&
                               matchCount == 0;
                bool ambiguous = cacheReady &&
                                 !hasMixedValues &&
                                 matchCount > 1;
                string warningMessage = GetWarningMessage(
                    currentAddress,
                    missing,
                    ambiguous,
                    matchCount);
                float messageHeight = GetMessageHeight(
                    warningMessage,
                    contentPosition.width);
                EditorUiProperty.Layout layout =
                    EditorUiProperty.CalculateLayout(
                        contentPosition,
                        EditorGUIUtility.singleLineHeight,
                        EditorUiProperty.GetLabelWidth(label),
                        false,
                        0f,
                        messageHeight);
                if (layout.Label.width > 0f)
                {
                    EditorGUI.LabelField(layout.Label, label);
                }

                EditorUiProperty.SelectorState state = ResolveState(
                    hasMixedValues,
                    cacheReady,
                    currentAddress,
                    matchCount);
                EditorUiProperty.UpdateSelectorContent(
                    _selectorContent,
                    currentAddress,
                    "Select Audio…",
                    state,
                    GetTooltip(
                        currentAddress,
                        entries,
                        cacheReady,
                        warningMessage));

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    if (EditorUiProperty.DrawSelector(
                            layout.Control,
                            _selectorContent,
                            state,
                            cacheReady))
                    {
                        UnityEngine.Object[] targets =
                            property.serializedObject.targetObjects;
                        string propertyPath = property.propertyPath;
                        property.serializedObject.ApplyModifiedProperties();
                        EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(targets);
                        PopupWindow.Show(
                            layout.Control,
                            new AudioAddressPicker(
                                entries,
                                currentAddress,
                                selected => TryApplySelection(
                                    targets,
                                    propertyPath,
                                    selected, snapshot, entries)));
                    }
                }

                if (!string.IsNullOrEmpty(warningMessage))
                {
                    EditorGUI.HelpBox(
                        layout.Message,
                        warningMessage,
                        MessageType.Warning);
                }
            }
            finally
            {
                contentScope.Dispose();
                EditorGUI.EndProperty();
            }
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            float availableWidth =
                EditorUiProperty.GetCurrentContentWidth();
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    availableWidth);
            }

            bool cacheReady =
                AudioAddressableEditorUtility.TryGetCachedEntries(out _);
            bool hasMixedValues = property.hasMultipleDifferentValues;
            string currentAddress = hasMixedValues
                ? string.Empty
                : property.stringValue;
            int matchCount = cacheReady && !hasMixedValues
                ? AudioAddressableEditorUtility.GetCachedEntryMatchCount(
                    currentAddress)
                : 0;
            bool missing = cacheReady &&
                           !hasMixedValues &&
                           !string.IsNullOrEmpty(currentAddress) &&
                           matchCount == 0;
            bool ambiguous = cacheReady &&
                             !hasMixedValues &&
                             matchCount > 1;
            string warningMessage = GetWarningMessage(
                currentAddress,
                missing,
                ambiguous,
                matchCount);

            return EditorUiProperty.GetHeight(
                availableWidth,
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                false,
                0f,
                GetMessageHeight(warningMessage, availableWidth));
        }

        internal static bool TryApplySelection(
            UnityEngine.Object[] targets, string propertyPath, string address,
            EditorUiSelectionSnapshot snapshot, AudioEntryInfo[] original)
        {
            if (!snapshot.IsCurrent())
            {
                return false;
            }

            AudioAddressableEditorUtility.InvalidateEntryCache();
            if (!IsSelectionCurrent(original, AudioAddressableEditorUtility.GetEntries(), address))
            {
                return false;
            }

            ApplySelection(targets, propertyPath, address);
            return true;
        }

        internal static bool IsSelectionCurrent(
            AudioEntryInfo[] original, AudioEntryInfo[] current, string address)
        {
            if (string.IsNullOrEmpty(address))
            {
                return true;
            }

            AudioClip originalClip = null;
            AudioClip currentClip = null;
            int originalCount = 0;
            int currentCount = 0;
            foreach (AudioEntryInfo entry in original)
            {
                if (entry.Address == address)
                {
                    originalClip = entry.Clip;
                    originalCount++;
                }
            }
            foreach (AudioEntryInfo entry in current)
            {
                if (entry.Address == address)
                {
                    currentClip = entry.Clip;
                    currentCount++;
                }
            }

            return originalCount == 1 && currentCount == 1 &&
                originalClip != null && originalClip == currentClip;
        }

        internal static void ApplySelection(
            UnityEngine.Object[] targets,
            string propertyPath,
            string selectedAddress)
        {
            if (targets == null)
            {
                throw new ArgumentNullException(nameof(targets));
            }

            if (string.IsNullOrEmpty(propertyPath))
            {
                throw new ArgumentException(
                    "Serialized property path cannot be empty.",
                    nameof(propertyPath));
            }

            EditorUiProperty.ApplyStringToTargets(
                targets,
                propertyPath,
                selectedAddress,
                "Select Audio Address");
        }

        internal static string BuildDisplayText(
            string currentAddress,
            bool hasMixedValues,
            bool cacheReady,
            AudioEntryInfo[] entries)
        {
            if (hasMixedValues)
            {
                return "—";
            }

            if (string.IsNullOrEmpty(currentAddress))
            {
                return cacheReady ? "None" : "None (catalog loading)";
            }

            if (!cacheReady)
            {
                return currentAddress;
            }

            int matchCount = CountMatches(entries, currentAddress);
            if (matchCount == 0)
            {
                return $"Missing: {currentAddress}";
            }

            return matchCount > 1
                ? $"Ambiguous: {currentAddress}"
                : currentAddress;
        }

        internal static EditorUiProperty.SelectorState ResolveState(
            bool hasMixedValues,
            bool cacheReady,
            string currentAddress,
            int matchCount)
        {
            if (hasMixedValues)
            {
                return EditorUiProperty.SelectorState.Mixed;
            }

            if (!cacheReady)
            {
                return EditorUiProperty.SelectorState.Loading;
            }

            if (string.IsNullOrEmpty(currentAddress))
            {
                return EditorUiProperty.SelectorState.Empty;
            }

            if (matchCount == 0)
            {
                return EditorUiProperty.SelectorState.Missing;
            }

            return matchCount > 1
                ? EditorUiProperty.SelectorState.Ambiguous
                : EditorUiProperty.SelectorState.Normal;
        }

        private static int CountMatches(
            AudioEntryInfo[] entries,
            string address)
        {
            if (entries == null || string.IsNullOrEmpty(address))
            {
                return 0;
            }

            int count = 0;
            for (int index = 0; index < entries.Length; index++)
            {
                if (string.Equals(
                        entries[index].Address,
                        address,
                        StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        private string GetTooltip(
            string currentAddress,
            AudioEntryInfo[] entries,
            bool cacheReady,
            string warningMessage)
        {
            if (!cacheReady)
            {
                return "Addressable audio entries are refreshing.";
            }

            if (!string.IsNullOrEmpty(warningMessage))
            {
                return warningMessage;
            }

            string resolved = currentAddress ?? string.Empty;
            if (ReferenceEquals(_tooltipEntries, entries) &&
                string.Equals(
                    _tooltipAddress,
                    resolved,
                    StringComparison.Ordinal))
            {
                return _tooltip;
            }

            _tooltipEntries = entries;
            _tooltipAddress = resolved;
            int index = FindCurrentIndex(entries, resolved);
            if (index < 0)
            {
                _tooltip = resolved;
                return _tooltip;
            }

            AudioEntryInfo entry = entries[index];
            _tooltip = string.IsNullOrEmpty(entry.GroupName)
                ? entry.AssetPath
                : $"{entry.GroupName}\n{entry.AssetPath}";
            return _tooltip;
        }

        private string GetWarningMessage(
            string address,
            bool missing,
            bool ambiguous,
            int matchCount)
        {
            int kind = missing ? 1 : ambiguous ? 2 : 0;
            if (kind == 0)
            {
                return string.Empty;
            }

            string resolved = address ?? string.Empty;
            if (_warningKind == kind &&
                _warningMatchCount == matchCount &&
                string.Equals(
                    _warningAddress,
                    resolved,
                    StringComparison.Ordinal))
            {
                return _warningMessage;
            }

            _warningKind = kind;
            _warningMatchCount = matchCount;
            _warningAddress = resolved;
            _warningMessage = missing
                ? $"Audio address '{resolved}' is not assigned to an " +
                  "Addressable AudioClip. Register it in Audio Manager, " +
                  "or choose another address."
                : $"Audio address '{resolved}' is assigned to " +
                  $"{matchCount} AudioClips. Keep one Addressables owner " +
                  "before using this address.";
            return _warningMessage;
        }

        private float GetMessageHeight(string message, float width)
        {
            if (string.IsNullOrEmpty(message))
            {
                return 0f;
            }

            _warningContent.text = message;
            return EditorUiProperty.GetHelpBoxHeight(
                _warningContent,
                width);
        }

        private static int FindCurrentIndex(
            AudioEntryInfo[] entries,
            string address)
        {
            if (entries == null)
            {
                return -1;
            }

            for (int index = 0; index < entries.Length; index++)
            {
                if (string.Equals(
                        entries[index].Address,
                        address,
                        StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
