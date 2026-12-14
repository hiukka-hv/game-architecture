using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// A screen or popup the navigator can show.
    /// </summary>
    public interface IUINavigationTarget
    {
        /// <summary>Gets the route id of the target.</summary>
        string Route { get; }
        /// <summary>Gets whether the target is a screen or a popup.</summary>
        UINavigationLayer Layer { get; }

        /// <summary>Gets the target ready before it is shown.</summary>
        Task PrepareAsync(UINavigationContext context, CancellationToken cancellationToken = default);

        /// <summary>Shows the target.</summary>
        Task EnterAsync(UINavigationContext context, CancellationToken cancellationToken = default);

        /// <summary>Hides the target.</summary>
        Task ExitAsync(UINavigationContext context, CancellationToken cancellationToken = default);

        /// <summary>Called when another target covers this one.</summary>
        Task PauseAsync(UINavigationContext context, CancellationToken cancellationToken = default);

        /// <summary>Called when this target is uncovered again.</summary>
        Task ResumeAsync(UINavigationContext context, CancellationToken cancellationToken = default);
    }
}
