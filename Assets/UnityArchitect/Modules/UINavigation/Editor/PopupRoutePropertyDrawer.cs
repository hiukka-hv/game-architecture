using System;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomPropertyDrawer(typeof(PopupRouteAttribute))]
    internal sealed class PopupRoutePropertyDrawer :
        UINavigationRoutePropertyDrawer<UINavigationCatalogEditorUtility.PopupOption>
    {
        public PopupRoutePropertyDrawer()
        {
            Context.UsesProjectCatalogs = true;
        }

        private Type _requiredTypeErrorType;
        private string _requiredTypeError;

        protected override string PropertyTypeError => "PopupRoute can only be used on a string field.";
        protected override string SelectorPlaceholder => "Select Popup…";
        protected override string PickerTitle => "Select Popup Route";
        protected override string AmbiguousDetail => "More than one catalog in the project lists this popup route.";

        private Type RequiredType => ((PopupRouteAttribute)attribute).RequiredTargetType;

        protected override string GetConfigurationError()
        {
            Type requiredType = RequiredType;

            if (requiredType == null || typeof(UnityUINavigationPopup).IsAssignableFrom(requiredType))
            {
                return null;
            }

            if (_requiredTypeErrorType != requiredType || string.IsNullOrEmpty(_requiredTypeError))
            {
                _requiredTypeErrorType = requiredType;
                _requiredTypeError =
                    $"PopupRoute filter '{requiredType.FullName}' must derive from UnityUINavigationPopup.";
            }

            return _requiredTypeError;
        }

        protected override UINavigationCatalogEditorUtility.PopupOption[] GetOptions(bool refresh)
        {
            return Context.GetPopups(RequiredType, refresh);
        }

        protected override string RouteOf(UINavigationCatalogEditorUtility.PopupOption option) => option.Route;

        protected override string LabelOf(UINavigationCatalogEditorUtility.PopupOption option) => option.Label;

        protected override string DetailOf(UINavigationCatalogEditorUtility.PopupOption option) => option.Detail;

        protected override int CountMatches(UINavigationCatalogEditorUtility.PopupOption[] options, string route)
        {
            return FindIndex(options, route) < 0 ? 0 : Context.CountPopupMatches(route);
        }

        protected override string MissingWarning(string value)
        {
            return $"Popup route '{value}' is not listed by any UI navigation catalog in the project.";
        }

        protected override string AmbiguousWarning(string value)
        {
            return $"Popup route '{value}' is listed by more than one UI navigation catalog in the project.";
        }
    }
}
