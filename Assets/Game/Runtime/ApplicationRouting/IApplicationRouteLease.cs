using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    public interface IApplicationRouteLease
    {
        UniTask ReleaseAsync(
            CancellationToken cancellationToken = default);
    }
}
