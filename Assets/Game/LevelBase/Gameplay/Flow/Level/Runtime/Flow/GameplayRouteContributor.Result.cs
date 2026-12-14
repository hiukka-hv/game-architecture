using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    internal sealed partial class GameplayRouteContributor
    {
        // Pays the win, then reports the outcome and shows it; the popup sees what was paid.
        private async Task SettleOutcomeAsync(LevelModeDefinition definition, GameplaySceneContext scene,
            LevelOutcome outcome, LevelWinRewards rewards)
        {
            if (rewards != null)
            {
                outcome = await rewards.PayAsync(outcome, definition.WinRewards);
            }

            OutcomeSettled?.Invoke(outcome);
            if (definition.Mode.ShowsResultPopup)
            {
                await ShowResultAsync(definition, scene, outcome);
            }
        }

        // Opens the result popup for a settled outcome; see LevelResultPopupRequest for the route and service.
        private async Task ShowResultAsync(LevelModeDefinition definition, GameplaySceneContext scene,
            LevelOutcome outcome)
        {
            string route = LevelResultPopupRequest.RouteFor(definition, _config.LevelResultPopupRoute, outcome);
            try
            {
                IUIPopupService popups = LevelResultPopupRequest.FindPopups(scene.SceneServices, _services);
                await popups.PresentAsync(new UINavigationRequest(route, outcome),
                    UIPopupPresentationMode.ReplaceCurrent, CancellationToken.None);
            }
            catch (Exception exception)
            {
                string message = $"Opening the level result popup '{route}' failed.";
                if (_services?.GetService(typeof(ILogService)) is ILogService logging)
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
