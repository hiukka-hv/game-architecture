using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Transition
{
    public interface ITransitionService
    {
        float Alpha { get; }

        bool IsCovered { get; }

        bool IsTransitioning { get; }

        int PendingCount { get; }

        UniTask CoverAsync(
            float duration,
            CancellationToken cancellationToken = default);

        UniTask RevealAsync(
            float duration,
            CancellationToken cancellationToken = default);

        void SetCoveredImmediate();

        void SetRevealedImmediate();
    }
}
