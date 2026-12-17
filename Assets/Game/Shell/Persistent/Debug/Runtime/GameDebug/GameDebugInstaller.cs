using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Configuration;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Diagnostics;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.GameDebug
{
    /// <summary>
    /// The Debug popup's home in the Persistent scene: it keeps the scenes' debug sections
    /// (<see cref="GameDebugSceneSections"/>) and floating buttons (<see cref="GameDebugShortcuts"/>). When the build
    /// allows debug (<see cref="GameRuntimeOptions.IsDebugEnabled"/>) it binds the pull-down gesture to the Persistent
    /// popup service and shows the shortcut bar.
    /// </summary>
    [AddComponentMenu("Game/Persistent Services/Game Debug")]
    [DisallowMultipleComponent]
    public sealed class GameDebugInstaller : UnitySceneServiceInstaller
    {
        [SerializeField] private GameDebugPullDown pullDown;

        protected override void ValidateConfiguration()
        {
            Require(pullDown, nameof(pullDown));
        }

        protected override void ConfigureServices(ServiceCollection services)
        {
            services.AddSingleton(new GameDebugSceneSections());
            services.AddSingleton(new GameDebugShortcuts());
            services.AddSingletonToCollection<IGameDebugSection>(provider => new OverlaysDebugSection(
                provider.GetService(typeof(DebugOverlaySettings)) as DebugOverlaySettings,
                provider.GetService(typeof(UnityRuntimeDebugHost)) as UnityRuntimeDebugHost));
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new PullDownLifetime(pullDown,
                provider));
        }

        private sealed class PullDownLifetime : ISceneServiceLifetime
        {
            private readonly GameDebugPullDown _pullDown;
            private readonly IServiceProvider _services;
            private GameDebugShortcutBar _shortcutBar;
            private IDisposable _appShortcuts;

            public PullDownLifetime(GameDebugPullDown pullDown, IServiceProvider services)
            {
                _pullDown = pullDown;
                _services = services;
            }

            public UniTask InitializeAsync(CancellationToken cancellationToken = default)
            {
                var options = _services.GetService(typeof(GameRuntimeOptions)) as GameRuntimeOptions;
                if (options?.IsDebugEnabled == true)
                {
                    var log = _services.GetService(typeof(ILogService)) as ILogService;
                    _pullDown.Bind(_services.GetRequiredService<IUIPopupService>(), log);
                    // App-wide and Persistent shortcuts stay for the session; scenes add and take back their own.
                    var shortcuts = _services.GetRequiredService<GameDebugShortcuts>();
                    _appShortcuts = shortcuts.Add(_services.GetServicesFromAllScopes<GameDebugShortcut>());
                    var overlays = _services.GetService(typeof(DebugOverlaySettings)) as DebugOverlaySettings;
                    _shortcutBar = GameDebugShortcutBar.Create(_pullDown.transform, shortcuts, log, overlays);
                }

                return UniTask.CompletedTask;
            }

            public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
            {
                if (_pullDown != null)
                {
                    _pullDown.Unbind();
                }

                if (_shortcutBar != null)
                {
                    UnityEngine.Object.Destroy(_shortcutBar.gameObject);
                }

                _shortcutBar = null;
                _appShortcuts?.Dispose();
                _appShortcuts = null;

                return UniTask.CompletedTask;
            }
        }
    }
}
