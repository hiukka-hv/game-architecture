using System;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// What a mode gets for the whole gameplay route, across every level and retry: the gameplay scene (with
    /// <see cref="GameplaySceneContext.ModeHudRoot"/> for a HUD shared by all levels) and the scene's services.
    /// Created when gameplay opens; main thread only.
    /// </summary>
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

        /// <summary>Resolves a service, or null when the route has none (for example without a gameplay UI).</summary>
        public T FindService<T>() where T : class => Services.GetService(typeof(T)) as T;

        /// <summary>Resolves a service the mode cannot run without, naming the mode when it is missing.</summary>
        public T GetService<T>() where T : class =>
            FindService<T>() ?? throw new InvalidOperationException(
                $"Mode '{ModeId}' requires the service {typeof(T).Name}.");
    }
}
