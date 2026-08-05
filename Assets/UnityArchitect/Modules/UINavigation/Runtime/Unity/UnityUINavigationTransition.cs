using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    public abstract class UnityUINavigationTransition :
        MonoBehaviour
    {
        public abstract UniTask EnterAsync(
            CanvasGroup canvasGroup,
            CancellationToken cancellationToken = default);

        public abstract UniTask ExitAsync(
            CanvasGroup canvasGroup,
            CancellationToken cancellationToken = default);

        public virtual void Validate()
        {
        }
    }
}
