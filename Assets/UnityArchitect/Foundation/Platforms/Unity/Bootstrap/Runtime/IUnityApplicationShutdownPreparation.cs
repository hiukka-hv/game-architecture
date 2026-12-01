using System.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    /// <summary>Stops admission and awaits owned operations before neutral scene activation and dependency teardown.</summary>
    /// <remarks>
    /// Implementations are invoked on the Unity main thread in reverse registration order.
    /// Requests are idempotent and may be repeated after failure. Do not release dependency ownership,
    /// await the application's shutdown task, or detach admitted work. Normal operation rollback may settle.
    /// </remarks>
    public interface IUnityApplicationShutdownPreparation
    {
        Task PrepareForShutdownAsync();
    }
}
