using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    /// <summary>
    /// Maps the state of a route field to the selector state the editor draws.
    /// </summary>
    internal static class UINavigationRouteDrawerSupport
    {
        internal static EditorUiProperty.SelectorState GetState(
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
    }
}
