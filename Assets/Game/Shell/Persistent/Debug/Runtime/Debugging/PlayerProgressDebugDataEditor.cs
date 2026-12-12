using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Debugging
{
    internal sealed class PlayerProgressDebugDataEditor<TData> : IDebugDataEditor where TData : class
    {
        private readonly GamePlayerProgressService _owner;
        private readonly PlayerProgressSession _session;
        private readonly PlayerProgressDataDefinition<TData> _definition;
        private readonly bool _isEditable;

        public PlayerProgressDebugDataEditor(GamePlayerProgressService owner, PlayerProgressSession session,
            PlayerProgressDataDefinition<TData> definition, bool editable)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _definition = definition ?? throw new ArgumentNullException(nameof(definition));
            _isEditable = editable;
        }

        public string Key => _definition.Id;
        public DebugDataCapabilities Capabilities => _isEditable && _owner.CanEditData
            ? DebugDataCapabilities.Apply | DebugDataCapabilities.Save : DebugDataCapabilities.ReadOnly;

        public Task<DebugDataSnapshot> ReadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequireSession();
            return Task.FromResult(Capture(_session.BeginEdit()));
        }

        public async Task<DebugDataApplyResult> WriteAsync(DebugDataSnapshot baseline,
            DebugDataSnapshot draft, bool persist, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequireSession();
            if ((Capabilities & DebugDataCapabilities.Apply) == 0)
            {
                throw new InvalidOperationException("This progress section is read only.");
            }
            if (baseline == null)
            {
                throw new ArgumentNullException(nameof(baseline));
            }
            baseline.RequireDraft(draft);
            PlayerProgressDraft transaction = _session.BeginEdit();
            baseline.RequireCurrent(Capture(transaction));
            transaction.Set(_definition, draft.Document.ToValue<TData>());
            PlayerProgressCommitResult result;
            try
            {
                result = await _owner.CommitAsync(_session, transaction, persist, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                // An I/O failure may happen after disk replacement. Do not report a definite failed save.
                return new DebugDataApplyResult(baseline, false, persist, null, exception.Message);
            }
            if (!result.Success)
            {
                return new DebugDataApplyResult(baseline, false, persist, persist ? false : (bool?)null,
                    $"{result.Status}: {result.Preparation?.Error}");
            }
            // Preserve the committed revision even if an observer subsequently changes the session.
            DebugDataSnapshot applied = new DebugDataSnapshot(this, result.Revision,
                draft.Document, _session, ContextLabel());
            return DebugDataApplyResult.Applied(applied, persist);
        }

        private DebugDataSnapshot Capture(PlayerProgressDraft transaction)
        {
            return new DebugDataSnapshot(this, transaction.Revision,
                new DebugDataDocument(transaction.Read(_definition)), _session, ContextLabel());
        }

        private string ContextLabel()
        {
            PlayerProgressProfile profile = _session.Profile;
            return $"{profile.Kind} / {profile.EnvironmentId} / {profile.SubjectId}";
        }

        private void RequireSession()
        {
            if (!ReferenceEquals(_owner.Session, _session))
            {
                throw new InvalidOperationException("Reload data for the active player session.");
            }
        }
    }
}
