using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Loading
{
    public interface ILoadingPresentation
    {
        void SetProgress(
            float progress,
            string messageLocalizationKey = null);

        UniTask ShowAsync(
            CancellationToken cancellationToken = default);
    }
}
