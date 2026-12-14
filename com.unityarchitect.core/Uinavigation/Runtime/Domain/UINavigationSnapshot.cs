using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Immutable view of the navigation stack.
    /// </summary>
    public sealed class UINavigationSnapshot
    {
        private readonly string[] _screenRoutes;
        private readonly string[] _popupRoutes;

        public IReadOnlyList<string> ScreenRoutes =>
            _screenRoutes;

        public IReadOnlyList<string> PopupRoutes =>
            _popupRoutes;

        public int QueuedPopupCount { get; }
        public bool IsNavigating { get; }

        internal UINavigationSnapshot(
            string[] screenRoutes,
            string[] popupRoutes,
            int queuedPopupCount,
            bool isNavigating)
        {
            _screenRoutes = screenRoutes
                ?? throw new ArgumentNullException(nameof(screenRoutes));
            _popupRoutes = popupRoutes
                ?? throw new ArgumentNullException(nameof(popupRoutes));
            QueuedPopupCount = queuedPopupCount;
            IsNavigating = isNavigating;
        }
    }
}
