using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    internal sealed partial class GameplayRouteContributor
    {
        // Opens the mode's win or lose popup, or the shared level result popup, with the settled outcome. Popups
        // are scene services of the gameplay scene, so they are looked up there first.
        private async Task ShowResultAsync(LevelModeDefinition definition, GameplaySceneContext scene,
            LevelOutcome outcome)
        {
            string fallback = _config.LevelResultPopupRoute;
            string route = outcome.Won ? definition.WinPopupRoute(fallback) : definition.LosePopupRoute(fallback);
            try
            {
                var popups = (scene.SceneServices?.GetService(typeof(IUIPopupService)) ??
                    _services.GetService(typeof(IUIPopupService))) as IUIPopupService;
                if (popups == null)
                {
                    throw new InvalidOperationException("No popup service is registered for the level result.");
                }

                await popups.PresentAsync(new UINavigationRequest(route, outcome),
                    UIPopupPresentationMode.ReplaceCurrent, CancellationToken.None);
            }
            catch (Exception exception)
            {
                string message = $"Opening the level result popup '{route}' failed.";
                if (_services.GetService(typeof(ILogService)) is ILogService logging)
                {
                    logging.For<GameplayRouteContributor>().Error(message, exception);
                }
                else
                {
                    UnityEngine.Debug.LogException(new InvalidOperationException(message, exception));
                }
            }
        }
    }
}
