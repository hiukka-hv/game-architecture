using System.Threading;
using System.Threading.Tasks;

namespace Game.Debugging
{
    internal interface IDebugDataEditor
    {
        string Key { get; }
        DebugDataCapabilities Capabilities { get; }
        Task<DebugDataSnapshot> ReadAsync(CancellationToken cancellationToken);
        Task<DebugDataApplyResult> WriteAsync(
            DebugDataSnapshot baseline,
            DebugDataSnapshot draft,
            bool persist,
            CancellationToken cancellationToken);
    }
}
