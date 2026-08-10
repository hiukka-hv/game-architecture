using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Transition
{
    public interface ITransitionService
    {
        bool IsCovered { get; }

        bool IsTransitioning { get; }

        UniTask CoverAsync(
            CancellationToken cancellationToken = default);

        UniTask CoverAsync(
            float duration,
            CancellationToken cancellationToken = default);

        UniTask RevealAsync(
            CancellationToken cancellationToken = default);

        UniTask RevealAsync(
            float duration,
            CancellationToken cancellationToken = default);

        void SetCoveredImmediate();

        void SetRevealedImmediate();
    }
}
