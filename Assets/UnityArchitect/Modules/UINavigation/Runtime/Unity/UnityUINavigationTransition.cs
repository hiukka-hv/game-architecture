using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Base class for transitions that animate a target in or out.
    /// </summary>
    public abstract class UnityUINavigationTransition :
        MonoBehaviour
    {
        public abstract UniTask EnterAsync(CanvasGroup canvasGroup, CancellationToken cancellationToken = default);

        public abstract UniTask ExitAsync(CanvasGroup canvasGroup, CancellationToken cancellationToken = default);

        public virtual void Validate()
        {
        }

        /// <summary>
        /// Called once when a catalog popup is loaded, with the scene's services, before it is shown. Transitions that
        /// read shared settings take them here.
        /// </summary>
        public virtual void Configure(IServiceProvider services)
        {
        }
    }
}
