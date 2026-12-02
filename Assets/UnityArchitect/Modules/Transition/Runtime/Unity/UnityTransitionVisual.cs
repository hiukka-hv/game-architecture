using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Transition
{
    /// <summary>
    /// Base class for the visual part of a transition.
    /// </summary>
    public abstract class UnityTransitionVisual :
        MonoBehaviour
    {
        public abstract bool IsCovered { get; }

        public abstract UniTask CoverAsync(float duration, CancellationToken cancellationToken = default);

        public abstract UniTask RevealAsync(float duration, CancellationToken cancellationToken = default);

        public abstract void SetCoveredImmediate();

        public abstract void SetRevealedImmediate();

        public abstract void Validate();
    }
}
