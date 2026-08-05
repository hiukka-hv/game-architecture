using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    public interface IUINavigationTarget
    {
        string Route { get; }
        UINavigationLayer Layer { get; }

        Task PrepareAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default);

        Task EnterAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default);

        Task ExitAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default);

        Task PauseAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default);

        Task ResumeAsync(
            UINavigationContext context,
            CancellationToken cancellationToken = default);
    }

    public interface IUINavigationTargetLease : IDisposable
    {
        IUINavigationTarget Target { get; }
    }

    public interface IUINavigationTargetProvider
    {
        void Validate(
            string route,
            UINavigationLayer layer);

        IUINavigationTargetLease AcquireInitial(
            string route,
            UINavigationLayer layer);

        Task<IUINavigationTargetLease> AcquireAsync(
            string route,
            UINavigationLayer layer,
            CancellationToken cancellationToken = default);
    }
}
