using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    /// <summary>
    /// Shared drawing for the string route fields that pick a screen or popup route from the loaded installer.
    /// </summary>
    /// <typeparam name="TOption">The option type the concrete drawer lists.</typeparam>
    internal abstract class UINavigationRoutePropertyDrawer<TOption> : PropertyDrawer
    {
        private static readonly GUIContent SelectorContent = new GUIContent();
        private static readonly GUIContent WarningContent = new GUIContent();
        private static readonly GUIContent ErrorContent = new GUIContent();

        private string _warningValue;
        private int _warningKind = -1;
        private string _warning;

        protected UINavigationRouteContext Context { get; } = new UINavigationRouteContext();

        protected abstract string PropertyTypeError { get; }
        protected abstract string SelectorPlaceholder { get; }
        protected abstract string PickerTitle { get; }
        protected abstract string AmbiguousDetail { get; }

        protected abstract TOption[] GetOptions(bool refresh);
        protected abstract string RouteOf(TOption option);
        protected abstract string LabelOf(TOption option);
        protected abstract string DetailOf(TOption option);
        protected abstract int CountMatches(TOption[] options, string route);
        protected abstract string MissingWarning(string value);
        protected abstract string AmbiguousWarning(string value);

        /// <summary>Returns an error for an invalid attribute configuration, or null when it is valid.</summary>
        protected virtual string GetConfigurationError() => null;

        public sealed override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var contentScope = new EditorUiProperty.ContentScope(position);

            try
            {
                Rect contentPosition = contentScope.Position;
                string error = GetBlockingError(property);

                if (error != null)
                {
                    EditorGUI.HelpBox(contentPosition, error, MessageType.Error);
                    return;
                }

                DrawSelector(contentPosition, property, label);
            }
            finally
            {
                contentScope.Dispose();
                EditorGUI.EndProperty();
            }
        }

        public sealed override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            string error = GetBlockingError(property);

            if (error != null)
            {
                ErrorContent.text = error;
                return EditorUiProperty.GetHelpBoxHeight(ErrorContent, EditorUiProperty.GetCurrentContentWidth());
            }

            RouteState state = Evaluate(property);
            float availableWidth = EditorUiProperty.GetCurrentContentWidth();
            float messageHeight = GetMessageHeight(GetWarning(state), availableWidth);
            float contextHeight = Context.UsesProjectCatalogs
                ? 0f
                : EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            return contextHeight +
                EditorUiProperty.GetHeight(
                    availableWidth,
                    EditorGUIUtility.singleLineHeight,
                    EditorUiProperty.GetLabelWidth(label),
                    false,
                    0f,
                    messageHeight);
        }

        private string GetBlockingError(SerializedProperty property)
        {
            return property.propertyType != SerializedPropertyType.String ? PropertyTypeError : GetConfigurationError();
        }

        private void DrawSelector(Rect contentPosition, SerializedProperty property, GUIContent label)
        {
            Context.Draw(ref contentPosition);
            RouteState state = Evaluate(property);
            string warning = GetWarning(state);
            EditorUiProperty.Layout layout = EditorUiProperty.CalculateLayout(
                contentPosition,
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                false,
                0f,
                GetMessageHeight(warning, contentPosition.width));

            if (layout.Label.width > 0f)
            {
                EditorGUI.LabelField(layout.Label, label);
            }

            EditorUiProperty.SelectorState selectorState = UINavigationRouteDrawerSupport.GetState(
                state.IsMixed,
                state.Ready,
                state.Value,
                state.Missing,
                state.Ambiguous);
            GUIContent content = EditorUiProperty.UpdateSelectorContent(
                SelectorContent,
                state.Value,
                SelectorPlaceholder,
                selectorState,
                GetTooltip(state));

            using (EditorUiProperty.AuthoringBusyScope())
            using (new EditorGUI.DisabledScope(!state.Ready))
            {
                if (EditorUiProperty.DrawSelector(layout.Control, content, selectorState))
                {
                    ShowPicker(layout.Control, property, state.Value);
                }
            }

            if (state.Missing || state.Ambiguous)
            {
                EditorGUI.HelpBox(layout.Message, warning, MessageType.Warning);
            }
        }

        private void ShowPicker(Rect control, SerializedProperty property, string value)
        {
            TOption[] refreshedOptions = GetOptions(true);
            property.serializedObject.ApplyModifiedProperties();
            PopupWindow.Show(
                control,
                new UINavigationRoutePicker(
                    PickerTitle,
                    BuildPickerOptions(refreshedOptions),
                    value,
                    property.serializedObject.targetObjects,
                    property.propertyPath,
                    () => BuildPickerOptions(GetOptions(true)),
                    Context.CaptureGuard()));
        }

        private RouteState Evaluate(SerializedProperty property)
        {
            bool isMixed = property.hasMultipleDifferentValues;
            bool ready = Context.IsReady;
            TOption[] options = GetOptions(false);
            string value = isMixed ? string.Empty : property.stringValue;
            bool checkable = ready && !isMixed;
            int matches = checkable ? CountMatches(options, value) : 0;
            bool hasValue = !string.IsNullOrEmpty(value);
            return new RouteState(
                options,
                value,
                isMixed,
                ready,
                checkable ? FindIndex(options, value) : -1,
                checkable && hasValue && matches == 0,
                checkable && hasValue && matches > 1);
        }

        protected int FindIndex(TOption[] options, string route)
        {
            for (int index = 0; index < options.Length; index++)
            {
                if (string.Equals(RouteOf(options[index]), route, StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

        private string GetTooltip(RouteState state)
        {
            if (!state.Ready)
            {
                return "Select a loaded scene Installer Context first.";
            }

            if (state.Ambiguous)
            {
                return AmbiguousDetail;
            }

            return state.CurrentIndex >= 0 ? DetailOf(state.Options[state.CurrentIndex]) : state.Value;
        }

        private UINavigationRoutePicker.Option[] BuildPickerOptions(TOption[] options)
        {
            var pickerOptions = new UINavigationRoutePicker.Option[options.Length];

            for (int index = 0; index < options.Length; index++)
            {
                TOption option = options[index];
                pickerOptions[index] = new UINavigationRoutePicker.Option(
                    RouteOf(option),
                    LabelOf(option),
                    DetailOf(option),
                    CountMatches(options, RouteOf(option)));
            }

            return pickerOptions;
        }

        private string GetWarning(RouteState state)
        {
            int kind = state.Missing ? 1 : state.Ambiguous ? 2 : 0;

            if (kind == 0)
            {
                return null;
            }

            if (_warningKind == kind && string.Equals(_warningValue, state.Value, StringComparison.Ordinal))
            {
                return _warning;
            }

            _warningKind = kind;
            _warningValue = state.Value;
            _warning = state.Missing ? MissingWarning(state.Value) : AmbiguousWarning(state.Value);
            return _warning;
        }

        private static float GetMessageHeight(string warning, float width)
        {
            if (string.IsNullOrEmpty(warning))
            {
                return 0f;
            }

            WarningContent.text = warning;
            return EditorUiProperty.GetHelpBoxHeight(WarningContent, width);
        }

        private readonly struct RouteState
        {
            public RouteState(
                TOption[] options,
                string value,
                bool isMixed,
                bool ready,
                int currentIndex,
                bool missing,
                bool ambiguous)
            {
                Options = options;
                Value = value;
                IsMixed = isMixed;
                Ready = ready;
                CurrentIndex = currentIndex;
                Missing = missing;
                Ambiguous = ambiguous;
            }

            public TOption[] Options { get; }
            public string Value { get; }
            public bool IsMixed { get; }
            public bool Ready { get; }
            public int CurrentIndex { get; }
            public bool Missing { get; }
            public bool Ambiguous { get; }
        }
    }
}
