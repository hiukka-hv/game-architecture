using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Transition
{
    /// <summary>Serializes transition presentation and input ownership.</summary>
    /// <remarks>Cancellation requests do not detach admitted visual work. Failed operations attempt recovery
    /// only while presentation ownership is valid. The application owner awaits settlement before teardown.</remarks>
    public interface ITransitionService
    {
        /// <summary>The last committed coverage state, not a guarantee of visual state after failed recovery or teardown.</summary>
        bool IsCovered { get; }
        bool IsTransitioning { get; }

        UniTask CoverAsync(CancellationToken cancellationToken = default);
        UniTask CoverAsync(float duration, CancellationToken cancellationToken = default);
        UniTask RevealAsync(CancellationToken cancellationToken = default);
        UniTask RevealAsync(float duration, CancellationToken cancellationToken = default);

        void SetCoveredImmediate();
        void SetRevealedImmediate();
    }
}
