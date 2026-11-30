using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    internal sealed class PlayerProgressLegacyImport
    {
        private readonly IReadOnlyList<IPlayerProgressLegacyImporter> _importers;
        private readonly GamePlayerProgressService _progress;
        private readonly ISaveService _save;
        private readonly IVersionedSaveService _versionedSave;

        public PlayerProgressLegacyImport(IReadOnlyList<IPlayerProgressLegacyImporter> importers,
            GamePlayerProgressService progress, ISaveService save, IVersionedSaveService versionedSave)
        {
            _importers = importers;
            _progress = progress;
            _save = save;
            _versionedSave = versionedSave;
        }

        public bool CanImport => _importers.Count > 0 && _progress.CanEditData &&
            IsUntouchedGuest(_progress.Session);

        private static bool IsUntouchedGuest(PlayerProgressSession session)
        {
            return session.Profile.Kind == PlayerProgressProfileKind.Guest &&
                session.Revision == 1 && session.DurableCheckpoint.Revision == 1 &&
                !session.Read(LegacyProgressImportData.Definition).Imported;
        }

        public async Task ImportAsync(bool confirmed, CancellationToken cancellationToken = default)
        {
            if (!confirmed)
            {
                throw new InvalidOperationException("Confirm ownership of the old local data before importing.");
            }

            PlayerProgressSession session = _progress.Session;
            using (GamePlayerProgressService.Operation operation = _progress.AcquireOperation(session))
            {
                PlayerProgressDraft draft = session.BeginEdit();
                if (!IsUntouchedGuest(session))
                {
                    throw new InvalidOperationException("Legacy import requires an untouched local guest profile.");
                }

                bool hasLegacyData = false;
                foreach (IPlayerProgressLegacyImporter importer in _importers)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    hasLegacyData |= await importer.StageAsync(draft, _save, _versionedSave, cancellationToken);
                }

                if (!hasLegacyData)
                {
                    throw new InvalidOperationException("No legacy data was found.");
                }

                draft.Set(LegacyProgressImportData.Definition, new LegacyProgressImportData { Imported = true });
                PlayerProgressCommitResult result = await operation.CommitAsync(draft, true, cancellationToken);
                if (!result.Success)
                {
                    throw new InvalidOperationException($"Legacy import rejected: {result.Status}. " +
                        result.Preparation?.Error);
                }
            }
        }
    }
}
