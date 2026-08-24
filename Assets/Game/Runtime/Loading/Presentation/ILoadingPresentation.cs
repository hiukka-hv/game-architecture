using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Loading
{
    public interface ILoadingPresentation
    {
        void SetProgress(float progress);

        UniTask ShowAsync(
            CancellationToken cancellationToken = default);
    }
}
