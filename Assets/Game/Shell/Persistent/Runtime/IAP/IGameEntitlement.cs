using System.Threading;
using System.Threading.Tasks;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// Reads the game's one durable purchase entitlement. Registered with the IAP services when the configured
    /// purchase processor is the game's own; consumers must treat it as optional.
    /// </summary>
    public interface IGameEntitlement
    {
        /// <summary>The catalog product that grants the entitlement.</summary>
        string ProductId { get; }

        /// <summary>Returns whether the entitlement is saved; throws when the stored state cannot be loaded.</summary>
        Task<bool> IsGrantedAsync(CancellationToken cancellationToken = default);
    }
}
