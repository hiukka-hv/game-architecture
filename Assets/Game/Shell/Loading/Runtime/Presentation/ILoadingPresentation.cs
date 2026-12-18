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

        /// <summary>Fades the presentation out; navigation calls it once the target route is entered.</summary>
        UniTask HideAsync(
            CancellationToken cancellationToken = default);
    }
}
