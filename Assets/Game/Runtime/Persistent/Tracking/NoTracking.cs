using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Tracking
{
    /// <summary>Stands in for an observer whose analytics or source service is missing.</summary>
    internal sealed class NoTracking : ISceneServiceLifetime
    {
        public static readonly NoTracking Instance = new NoTracking();

        private NoTracking()
        {
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;
    }
}
