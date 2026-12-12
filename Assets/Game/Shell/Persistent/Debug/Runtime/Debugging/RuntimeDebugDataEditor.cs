using System;
using System.Threading;
using System.Threading.Tasks;

namespace Game.Debugging
{
    internal sealed class RuntimeDebugDataEditor<TValue> : IDebugDataEditor
    {
        private readonly Func<CancellationToken, Task<DebugDataSnapshot>> _read;
        private readonly Func<DebugDataSnapshot, TValue, bool, CancellationToken, Task<DebugDataApplyResult>> _apply;
        private readonly Func<DebugDataCapabilities> _capabilities;

        public RuntimeDebugDataEditor(
            string key,
            Func<CancellationToken, Task<DebugDataSnapshot>> read,
            Func<DebugDataSnapshot, TValue, bool, CancellationToken, Task<DebugDataApplyResult>> apply,
            Func<DebugDataCapabilities> capabilities)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _apply = apply ?? throw new ArgumentNullException(nameof(apply));
            _capabilities = capabilities ?? throw new ArgumentNullException(nameof(capabilities));
        }

        public string Key { get; }
        public DebugDataCapabilities Capabilities => _capabilities();

        public Task<DebugDataSnapshot> ReadAsync(CancellationToken cancellationToken) => _read(cancellationToken);

        public Task<DebugDataApplyResult> WriteAsync(
            DebugDataSnapshot baseline, DebugDataSnapshot draft, bool persist, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DebugDataCapabilities required = DebugDataCapabilities.Apply |
                (persist ? DebugDataCapabilities.Save : DebugDataCapabilities.ReadOnly);
            if ((Capabilities & required) != required)
            {
                throw new InvalidOperationException("This data owner does not support the requested operation.");
            }
            baseline.RequireDraft(draft);
            if (draft.Document == null)
            {
                throw new ArgumentException("A structured data draft is required.");
            }
            return _apply(baseline, draft.Document.ToValue<TValue>(), persist, cancellationToken);
        }
    }
}
