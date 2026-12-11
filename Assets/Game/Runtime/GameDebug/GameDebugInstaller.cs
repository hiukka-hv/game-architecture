using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Configuration;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.GameDebug
{
    /// <summary>
    /// The Debug popup's home in the Persistent scene: it keeps the scenes' debug sections
    /// (<see cref="GameDebugSceneSections"/>) and binds the pull-down gesture to the Persistent popup service when the
    /// build allows debug (<see cref="GameRuntimeOptions.IsDebugEnabled"/>).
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
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new PullDownLifetime(pullDown,
                provider));
        }

        private sealed class PullDownLifetime : ISceneServiceLifetime
        {
            private readonly GameDebugPullDown _pullDown;
            private readonly IServiceProvider _services;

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
                    _pullDown.Bind(_services.GetRequiredService<IUIPopupService>(),
                        _services.GetService(typeof(ILogService)) as ILogService);
                }

                return UniTask.CompletedTask;
            }

            public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
            {
                if (_pullDown != null)
                {
                    _pullDown.Unbind();
                }

                return UniTask.CompletedTask;
            }
        }
    }
}
