using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    /// <summary>Inspector drawer that picks an Addressables audio address.</summary>
    [CustomPropertyDrawer(typeof(AudioAddressAttribute))]
    public sealed class AudioAddressPropertyDrawer : PropertyDrawer
    {
        private static readonly GUIContent SchemaErrorContent = new GUIContent("AudioAddress can only be used on a string field.");

        private readonly GUIContent _selectorContent = new GUIContent();
        private readonly GUIContent _warningContent = new GUIContent();
        private string _warningAddress = string.Empty;
        private int _warningKind;
        private int _warningMatchCount;
        private string _warningMessage = string.Empty;
        private AudioEntryInfo[] _tooltipEntries;
        private string _tooltipAddress = string.Empty;
        private string _tooltip = string.Empty;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var contentScope = new EditorUiProperty.ContentScope(position);

            try
            {
                Rect contentPosition = contentScope.Position;

                if (property.propertyType != SerializedPropertyType.String)
                {
                    EditorGUI.HelpBox(contentPosition, SchemaErrorContent.text, MessageType.Error);
                    return;
                }

                DrawSelector(contentPosition, property, label, ReadFieldState(property));
            }
            finally
            {
                contentScope.Dispose();
                EditorGUI.EndProperty();
            }
        }

        private void DrawSelector(Rect contentPosition, SerializedProperty property, GUIContent label, FieldState field)
        {
            float messageHeight = GetMessageHeight(field.Warning, contentPosition.width);
            EditorUiProperty.Layout layout = EditorUiProperty.CalculateLayout(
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
                field.HasMixedValues,
                field.CacheReady,
                field.Address,
                field.MatchCount);
            EditorUiProperty.UpdateSelectorContent(
                _selectorContent,
                field.Address,
                "Select Audio…",
                state,
                GetTooltip(field.Address, field.Entries, field.CacheReady, field.Warning));

            using (EditorUiProperty.AuthoringBusyScope())
            {
                if (EditorUiProperty.DrawSelector(layout.Control, _selectorContent, state, field.CacheReady))
                {
                    ShowPicker(layout.Control, property, field);
                }
            }

            if (!string.IsNullOrEmpty(field.Warning))
            {
                EditorGUI.HelpBox(layout.Message, field.Warning, MessageType.Warning);
            }
        }

        private static void ShowPicker(Rect control, SerializedProperty property, FieldState field)
        {
            UnityEngine.Object[] targets = property.serializedObject.targetObjects;
            string propertyPath = property.propertyPath;
            property.serializedObject.ApplyModifiedProperties();
            var snapshot = new EditorUiSelectionSnapshot(targets);
            AudioEntryInfo[] entries = field.Entries;
            PopupWindow.Show(
                control,
                new AudioAddressPicker(
                    entries,
                    field.Address,
                    selected => TryApplySelection(targets, propertyPath, selected, snapshot, entries)));
        }

        /// <summary>Everything the drawer derives from the property: cache state, current address and warning.</summary>
        private struct FieldState
        {
            public bool CacheReady;
            public AudioEntryInfo[] Entries;
            public bool HasMixedValues;
            public string Address;
            public int MatchCount;
            public string Warning;
        }

        private FieldState ReadFieldState(SerializedProperty property)
        {
            var field = new FieldState
            {
                CacheReady = AudioAddressableEditorUtility.TryGetCachedEntries(out AudioEntryInfo[] entries),
                Entries = entries,
                HasMixedValues = property.hasMultipleDifferentValues
            };
            field.Address = field.HasMixedValues ? string.Empty : property.stringValue;
            field.MatchCount = field.CacheReady && !field.HasMixedValues
                ? AudioAddressableEditorUtility.GetCachedEntryMatchCount(field.Address)
                : 0;

            bool checkable = field.CacheReady && !field.HasMixedValues;
            bool missing = checkable && !string.IsNullOrEmpty(field.Address) && field.MatchCount == 0;
            bool ambiguous = checkable && field.MatchCount > 1;
            field.Warning = GetWarningMessage(field.Address, missing, ambiguous, field.MatchCount);
            return field;
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float availableWidth = EditorUiProperty.GetCurrentContentWidth();

            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(SchemaErrorContent, availableWidth);
            }

            return EditorUiProperty.GetHeight(
                availableWidth,
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                false,
                0f,
                GetMessageHeight(ReadFieldState(property).Warning, availableWidth));
        }

        internal static bool TryApplySelection(
            UnityEngine.Object[] targets, string propertyPath, string address,
            EditorUiSelectionSnapshot snapshot, AudioEntryInfo[] original)
        {
            if (!snapshot.IsCurrent())
            {
                return false;
            }

            if (!string.IsNullOrEmpty(address))
            {
                AudioAddressableEditorUtility.InvalidateEntryCache();
                AudioEntryInfo[] current = AudioAddressableEditorUtility.GetEntries();
                if (AudioAddressableEditorUtility.GetCachedEntryMatchCount(address) != 1 ||
                    !IsSelectionCurrent(original, current, address))
                {
                    return false;
                }
            }

            if (!snapshot.IsCurrent())
            {
                return false;
            }

            ApplySelection(targets, propertyPath, address);
            return true;
        }

        internal static bool IsSelectionCurrent(AudioEntryInfo[] original, AudioEntryInfo[] current, string address)
        {
            if (string.IsNullOrEmpty(address))
            {
                return true;
            }

            AudioClip originalClip = null;
            AudioClip currentClip = null;
            int originalCount = 0;
            int currentCount = 0;
            foreach (AudioEntryInfo entry in original ?? Array.Empty<AudioEntryInfo>())
            {
                if (entry != null && string.Equals(entry.Address, address, StringComparison.Ordinal))
                {
                    originalClip = entry.Clip;
                    originalCount++;
                }
            }
            foreach (AudioEntryInfo entry in current ?? Array.Empty<AudioEntryInfo>())
            {
                if (entry != null && string.Equals(entry.Address, address, StringComparison.Ordinal))
                {
                    currentClip = entry.Clip;
                    currentCount++;
                }
            }

            return originalCount == 1 && currentCount == 1 &&
                originalClip != null && originalClip == currentClip;
        }

        internal static void ApplySelection(UnityEngine.Object[] targets, string propertyPath, string selectedAddress)
        {
            if (targets == null)
            {
                throw new ArgumentNullException(nameof(targets));
            }

            if (string.IsNullOrEmpty(propertyPath))
            {
                throw new ArgumentException("Serialized property path cannot be empty.", nameof(propertyPath));
            }

            EditorUiProperty.ApplyStringToTargets(targets, propertyPath, selectedAddress, "Select Audio Address");
        }

        internal static string BuildDisplayText(string currentAddress, bool hasMixedValues, bool cacheReady, AudioEntryInfo[] entries)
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

        internal static EditorUiProperty.SelectorState ResolveState(bool hasMixedValues, bool cacheReady, string currentAddress, int matchCount)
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

        private static int CountMatches(AudioEntryInfo[] entries, string address)
        {
            if (entries == null || string.IsNullOrEmpty(address))
            {
                return 0;
            }

            int count = 0;
            for (int index = 0; index < entries.Length; index++)
            {
                if (string.Equals(entries[index].Address, address, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        private string GetTooltip(string currentAddress, AudioEntryInfo[] entries, bool cacheReady, string warningMessage)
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
                string.Equals(_tooltipAddress, resolved, StringComparison.Ordinal))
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

        private string GetWarningMessage(string address, bool missing, bool ambiguous, int matchCount)
        {
            int kind = missing ? 1 : ambiguous ? 2 : 0;
            if (kind == 0)
            {
                return string.Empty;
            }

            string resolved = address ?? string.Empty;
            if (_warningKind == kind &&
                _warningMatchCount == matchCount &&
                string.Equals(_warningAddress, resolved, StringComparison.Ordinal))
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
                  $"{matchCount} direct Addressables entries. Keep one owner " +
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
            return EditorUiProperty.GetHelpBoxHeight(_warningContent, width);
        }

        private static int FindCurrentIndex(AudioEntryInfo[] entries, string address)
        {
            if (entries == null)
            {
                return -1;
            }

            for (int index = 0; index < entries.Length; index++)
            {
                if (string.Equals(entries[index].Address, address, StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
