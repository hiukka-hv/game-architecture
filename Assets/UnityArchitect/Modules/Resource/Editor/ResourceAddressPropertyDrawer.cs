using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    [CustomPropertyDrawer(typeof(ResourceAddressAttribute))]
    public sealed class ResourceAddressPropertyDrawer : EditorUiSelectorDrawer
    {
        private ResourceAddressEditorUtility.ResourceOption[] _tooltipOptions;
        private string _tooltipValue;
        private int _tooltipMatches = -1;
        private string _tooltip;
        private string _warningValue;
        private int _warningKind = -1;
        private string _warning;

        protected override string Placeholder => "Select Resource…";
        protected override string SchemaError => "ResourceAddress can only be used on a string field.";

        protected override Selection Describe(SerializedProperty property)
        {
            ResourceAddressAttribute addressAttribute = (ResourceAddressAttribute)attribute;
            bool isMixed = property.hasMultipleDifferentValues;
            bool cacheReady = ResourceAddressEditorUtility.TryGetCachedOptions(
                addressAttribute.AssetType,
                addressAttribute.AddressPrefix,
                out ResourceAddressEditorUtility.ResourceOption[] options);
            string value = isMixed ? string.Empty : property.stringValue;
            int matches = cacheReady && !isMixed ? ResourceAddressEditorUtility.CountMatches(options, value) : 0;
            bool missing = cacheReady && !isMixed && !string.IsNullOrEmpty(value) && matches == 0;
            bool ambiguous = cacheReady && !isMixed && matches > 1;
            string tooltip = cacheReady
                ? GetTooltip(options, value, matches)
                : "Resources are refreshing; open to refresh now.";
            return new Selection(value, GetState(isMixed, cacheReady, value, missing, ambiguous), tooltip,
                GetWarning(value, missing, ambiguous));
        }

        protected override void ShowPicker(SerializedProperty property, Rect anchor, string currentValue)
        {
            ResourceAddressAttribute addressAttribute = (ResourceAddressAttribute)attribute;
            ResourceAddressEditorUtility.ResourceOption[] pickerOptions =
                ResourceAddressEditorUtility.GetOptions(addressAttribute.AssetType, addressAttribute.AddressPrefix);
            UnityEngine.Object[] targets = property.serializedObject.targetObjects;
            string propertyPath = property.propertyPath;
            property.serializedObject.ApplyModifiedProperties();
            EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(targets);
            PopupWindow.Show(
                anchor,
                new ResourceAddressPicker(
                    pickerOptions,
                    currentValue,
                    selected => ResourceAddressEditorUtility.TryApplySelection(
                        targets,
                        propertyPath,
                        selected,
                        snapshot,
                        pickerOptions,
                        addressAttribute.AssetType,
                        addressAttribute.AddressPrefix)));
        }

        private string GetWarning(string value, bool missing, bool ambiguous)
        {
            int kind = missing ? 1 : ambiguous ? 2 : 0;
            if (kind == 0)
            {
                return null;
            }

            if (_warningKind == kind && string.Equals(_warningValue, value, StringComparison.Ordinal))
            {
                return _warning;
            }

            _warningKind = kind;
            _warningValue = value;
            _warning = missing
                ? $"Address '{value}' is not compatible with this resource field's type and prefix filters."
                : $"Address '{value}' is registered more than once and is ambiguous.";
            return _warning;
        }

        private static EditorUiProperty.SelectorState GetState(
            bool isMixed,
            bool cacheReady,
            string value,
            bool isMissing,
            bool isAmbiguous)
        {
            if (isMixed)
            {
                return EditorUiProperty.SelectorState.Mixed;
            }

            if (isMissing)
            {
                return EditorUiProperty.SelectorState.Missing;
            }

            if (isAmbiguous)
            {
                return EditorUiProperty.SelectorState.Ambiguous;
            }

            if (!cacheReady)
            {
                return EditorUiProperty.SelectorState.Loading;
            }

            return string.IsNullOrEmpty(value)
                ? EditorUiProperty.SelectorState.Empty
                : EditorUiProperty.SelectorState.Normal;
        }

        private string GetTooltip(ResourceAddressEditorUtility.ResourceOption[] options, string value, int matches)
        {
            if (ReferenceEquals(_tooltipOptions, options) && _tooltipMatches == matches &&
                string.Equals(_tooltipValue, value, StringComparison.Ordinal))
            {
                return _tooltip;
            }

            _tooltipOptions = options;
            _tooltipValue = value;
            _tooltipMatches = matches;
            if (matches == 1 && ResourceAddressEditorUtility.TryGetUniqueOption(
                    options, value, out ResourceAddressEditorUtility.ResourceOption option))
            {
                _tooltip = option.Detail;
                return _tooltip;
            }

            _tooltip = matches > 1 ? "Multiple Addressable entries use this address." : value;
            return _tooltip;
        }
    }
}
