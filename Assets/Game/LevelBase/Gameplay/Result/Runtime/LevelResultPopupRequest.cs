using System;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    internal static class LevelResultPopupRequest
    {
        public static string RouteFor(LevelModeDefinition definition, string sharedRoute, LevelOutcome outcome) =>
            outcome.Won ? definition.WinPopupRoute(sharedRoute) : definition.LosePopupRoute(sharedRoute);

        public static IUIPopupService FindPopups(IServiceProvider sceneServices, IServiceProvider appServices) =>
            (sceneServices?.GetService(typeof(IUIPopupService)) ?? appServices?.GetService(typeof(IUIPopupService)))
            as IUIPopupService ?? throw new InvalidOperationException(
                "No popup service is registered for the level result.");
    }
}
