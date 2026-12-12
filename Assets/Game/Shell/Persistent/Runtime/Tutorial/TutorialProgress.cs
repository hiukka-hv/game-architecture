using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Tutorial;

namespace Game.Tutorial
{
    /// <summary>The ids of the tutorials the player finished, saved with the player's progress.</summary>
    [Serializable]
    public sealed class TutorialProgressData
    {
        public List<string> Completed = new List<string>();
    }

    /// <summary>
    /// Keeps finished tutorials in player progress. A finished id counts at once; the save follows and a failed save
    /// is logged, so the tutorial may show again next session. The section is optional: older saves load with none.
    /// Main thread only.
    /// </summary>
    internal sealed class TutorialProgressStore : ITutorialProgressStore, IPlayerProgressDefinitionContributor
    {
        internal static readonly PlayerProgressDataDefinition<TutorialProgressData> Definition =
            new PlayerProgressDataDefinition<TutorialProgressData>("tutorial.progress", 1,
                () => new TutorialProgressData(), data => data.Completed == null || data.Completed.Contains(null)
                    ? "Invalid tutorial progress." : null, isRequired: false);

        private const int MaxAttempts = 3;

        private readonly GamePlayerProgressService _progress;
        private readonly ILogService _logging;
        private readonly HashSet<string> _pending = new HashSet<string>();

        public TutorialProgressStore()
        {
        }

        public TutorialProgressStore(GamePlayerProgressService progress, ILogService logging)
        {
            _progress = progress;
            _logging = logging;
        }

        public void RegisterDefinitions(GamePlayerProgressCatalog catalog) => catalog.Register(Definition);

        public bool IsCompleted(string tutorialId) =>
            _pending.Contains(tutorialId) || (_progress != null && _progress.IsOpen &&
                Read(() => _progress.Session.Read(Definition)).Completed.Contains(tutorialId));

        public void MarkCompleted(string tutorialId)
        {
            if (!_pending.Add(tutorialId) || _progress == null || !_progress.IsOpen)
            {
                return;
            }

            _ = SaveAsync(tutorialId);
        }

        private async Task SaveAsync(string tutorialId)
        {
            try
            {
                PlayerProgressSession session = _progress.Session;
                using (GamePlayerProgressService.Operation operation = _progress.AcquireOperation(session))
                {
                    for (int attempt = 0; attempt < MaxAttempts; attempt++)
                    {
                        PlayerProgressDraft draft = session.BeginEdit();
                        TutorialProgressData data = Read(() => draft.Read(Definition));
                        if (data.Completed.Contains(tutorialId))
                        {
                            return;
                        }

                        data.Completed.Add(tutorialId);
                        draft.Set(Definition, data);
                        PlayerProgressCommitResult commit =
                            await operation.CommitAsync(draft, true, CancellationToken.None);
                        if (commit.Success)
                        {
                            return;
                        }

                        if (commit.Status != PlayerProgressCommitStatus.StaleDraft)
                        {
                            break;
                        }
                    }
                }

                _logging?.Warning($"Tutorial '{tutorialId}' was not saved as done.");
            }
            catch (Exception exception)
            {
                _logging?.Warning($"Tutorial '{tutorialId}' was not saved as done.", exception);
            }
        }

        private static TutorialProgressData Read(Func<TutorialProgressData> read)
        {
            try
            {
                return read() ?? new TutorialProgressData();
            }
            catch (KeyNotFoundException)
            {
                return new TutorialProgressData();
            }
        }
    }
}
