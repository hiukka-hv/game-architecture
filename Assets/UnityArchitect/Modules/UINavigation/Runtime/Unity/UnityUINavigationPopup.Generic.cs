using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    public abstract class UnityUINavigationPopup<TPayload> :
        UnityUINavigationPopup
    {
        protected sealed override UniTask OnPrepareAsync(
            object payload,
            CancellationToken cancellationToken)
        {
            if (payload is TPayload typedPayload)
            {
                return OnPrepareAsync(typedPayload, cancellationToken);
            }

            if (payload == null && default(TPayload) is null)
            {
                return OnPrepareAsync(default, cancellationToken);
            }

            string actualType = payload == null
                ? "null"
                : payload.GetType().FullName;

            throw new InvalidOperationException(
                $"UI Navigation popup route '{Route}' requires payload " +
                $"'{typeof(TPayload).FullName}', but received " +
                $"'{actualType}'.");
        }

        protected abstract UniTask OnPrepareAsync(
            TPayload payload,
            CancellationToken cancellationToken);
    }
}
