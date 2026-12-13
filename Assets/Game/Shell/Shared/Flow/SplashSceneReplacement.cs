using System;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Flow
{
    /// <summary>
    /// The splash scene a game's feature set shows in place of the shell's. Registered with the application only
    /// when a feature set supplies one. Immutable.
    /// </summary>
    public sealed class SplashSceneReplacement
    {
        public SplashSceneReplacement(GameScene scene)
        {
            Scene = scene ? scene : throw new ArgumentNullException(nameof(scene));
        }

        public GameScene Scene { get; }

        /// <summary>The replacement when there is one, else the shell's own splash scene.</summary>
        public static GameScene Resolve(GameFlowContext context, GameScene own) =>
            context.GetService<SplashSceneReplacement>()?.Scene ?? own;
    }
}
