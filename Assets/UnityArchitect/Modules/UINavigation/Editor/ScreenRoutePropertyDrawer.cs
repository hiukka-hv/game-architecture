using UnityEditor;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomPropertyDrawer(typeof(ScreenRouteAttribute))]
    internal sealed class ScreenRoutePropertyDrawer :
        UINavigationRoutePropertyDrawer<UINavigationRouteEditorUtility.ScreenOption>
    {
        protected override string PropertyTypeError => "ScreenRoute can only be used on a string field.";
        protected override string SelectorPlaceholder => "Select Screen…";
        protected override string PickerTitle => "Select Screen Route";
        protected override string AmbiguousDetail => "Multiple loaded screens define this route.";

        protected override UINavigationRouteEditorUtility.ScreenOption[] GetOptions(bool refresh)
        {
            return Context.GetScreens(refresh);
        }

        protected override string RouteOf(UINavigationRouteEditorUtility.ScreenOption option) => option.Route;

        protected override string LabelOf(UINavigationRouteEditorUtility.ScreenOption option) => option.Label;

        protected override string DetailOf(UINavigationRouteEditorUtility.ScreenOption option) => option.Detail;

        protected override int CountMatches(UINavigationRouteEditorUtility.ScreenOption[] options, string route)
        {
            return UINavigationRouteEditorUtility.CountRouteMatches(options, route);
        }

        protected override string MissingWarning(string value)
        {
            return $"Screen route '{value}' is not present in a loaded UI Navigation Installer selected as context.";
        }

        protected override string AmbiguousWarning(string value)
        {
            return $"Screen route '{value}' belongs to more than one loaded screen.";
        }
    }
}
