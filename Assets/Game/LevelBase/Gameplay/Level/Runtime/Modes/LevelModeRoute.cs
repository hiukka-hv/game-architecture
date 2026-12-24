using System;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class LevelModeRoute
    {
        internal LevelModeRoute(string modeId, GameplaySceneContext scene, IServiceProvider services)
        {
            ModeId = modeId;
            Scene = scene ? scene : throw new ArgumentNullException(nameof(scene));
            Services = services ?? throw new ArgumentNullException(nameof(services));
        }

        public string ModeId { get; }
        public GameplaySceneContext Scene { get; }
        public IServiceProvider Services { get; }

        public T FindService<T>() where T : class => Services.GetService(typeof(T)) as T;

        public T GetService<T>() where T : class =>
            FindService<T>() ?? throw new InvalidOperationException(
                $"Mode '{ModeId}' requires the service {typeof(T).Name}.");
    }
}
