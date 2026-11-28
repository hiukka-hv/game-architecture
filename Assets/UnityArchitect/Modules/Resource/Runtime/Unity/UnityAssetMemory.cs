using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource
{
    internal sealed class UnityAssetMemory : IUnityAssetMemory
    {
        public Task UnloadUnusedAssetsAsync(CancellationToken cancellationToken = default)
        {
            return UnloadAsync(cancellationToken).AsTask();
        }

        private static async UniTask UnloadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            // The Unity operation cannot be cancelled once started; finish it so
            // callers never reveal content while it is still running.
            await Resources.UnloadUnusedAssets().ToUniTask(
                cancellationToken: CancellationToken.None);
        }
    }
}
