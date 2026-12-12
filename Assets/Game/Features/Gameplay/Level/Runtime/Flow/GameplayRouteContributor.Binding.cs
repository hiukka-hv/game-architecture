using System;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Time;

namespace Game.Gameplay
{
    internal sealed partial class GameplayRouteContributor
    {
        private sealed class GameplayRouteBinding
        {
            public IGameplayView View { get; }
            public GameplaySceneContext SceneContext { get; }

            public GameplayRouteBinding(
                IGameplayView view,
                GameplaySceneContext sceneContext)
            {
                View = view ?? throw new ArgumentNullException(nameof(view));
                SceneContext = sceneContext
                    ?? throw new ArgumentNullException(nameof(sceneContext));
            }

            public bool Matches(
                IGameplayView view,
                GameplaySceneContext sceneContext)
            {
                return ReferenceEquals(View, view) &&
                       ReferenceEquals(SceneContext, sceneContext);
            }
        }
    }
}
