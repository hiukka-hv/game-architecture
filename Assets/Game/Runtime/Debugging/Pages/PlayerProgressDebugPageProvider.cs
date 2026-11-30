using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Configuration;
using Game.Persistent;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Debugging
{
    internal sealed class PlayerProgressDebugPageProvider : IDebugPageProvider, IDebugPageGroupProvider
    {
        private readonly DebugServiceAccessor _services;
        private string _message = string.Empty;
        private bool _isBusy;
        private PlayerProgressCloudReadResult _selectedObservation;
        private int _candidateIndex;
        private IReadOnlyList<string> _candidateLabels = new[] { "Choose a snapshot" };

        public PlayerProgressDebugPageProvider(DebugServiceAccessor services)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
        }

        public string Id => "player-progress";
        public string DisplayName => "Player Progress";
        public DebugPageGroup Group => DebugPageGroup.Modules;
        public int Order => 20;

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Value("Profile", ProfileLabel)
                .Value("Status", StatusLabel)
                .Value("Unsaved changes", UnsavedLabel)
                .Control(new DebugButton("Save local", token => ExecuteAsync(SaveAsync, token)))
                .When(CanSaveProgress)
                .Control(new DebugButton("Load local", token => ExecuteAsync(LoadProgressAsync, token), true))
                .When(() => !_isBusy && CanLoadProgress())
                .Value("Load behavior", () =>
                    "Restores the last saved progress and rebuilds the play session at the initial route.")
                .When(() => !_isBusy && CanLoadProgress())
                .Control(new DebugButton("Retry Load", token => ExecuteAsync(RetryProgressAsync, token)))
                .When(() => !_isBusy && CanRetryProgress())
                .Control(new DebugButton("Import old data", token => ExecuteAsync(ImportLegacyAsync, token), true))
                .When(() => !_isBusy && CanImportLegacy())
                .Value("Legacy import", () =>
                    "Imports legacy feature saves into this untouched guest. Original files are retained.")
                .When(() => !_isBusy && CanImportLegacy())
                .TextField("Player ID", () => Lookup?.PlayerId ?? string.Empty, SetLookupPlayerId,
                    "Source player to copy for QA")
                .When(CanUseLookup)
                .Value("QA lookup", () => Lookup == null ? "Unavailable" :
                    string.IsNullOrEmpty(Lookup.UnavailableReason) ? Lookup.Message : Lookup.UnavailableReason)
                .When(CanUseLookup)
                .Control(new DebugButton("Fetch player data", token => ExecuteAsync(FetchPlayerAsync, token)))
                .When(() => CanUseLookup() && !_isBusy && Lookup != null && !Lookup.IsBusy &&
                    string.IsNullOrEmpty(Lookup.UnavailableReason))
                .Control(new DebugButton("Cancel lookup", token =>
                {
                    token.ThrowIfCancellationRequested();
                    Lookup.Cancel();
                    return System.Threading.Tasks.Task.CompletedTask;
                }))
                .When(() => Lookup != null && Lookup.IsBusy)
                .Control(new DebugChoice("Player snapshot", CandidateLabels, () => _candidateIndex,
                    index => SelectCandidate(index)))
                .When(() => CanUseLookup() && HasCandidates())
                .Value("QA copy behavior", () =>
                    "Copies all saved sections locally and reloads through Init. Exit restores the previous profile.")
                .When(() => CanUseLookup() && HasCandidates())
                .Control(new DebugButton("Use player copy", token => ExecuteAsync(ApplyPlayerAsync, token), true))
                .When(() => CanUseLookup() && !_isBusy && CanLoadProgress() &&
                    HasCandidates() && _candidateIndex > 0 && Qa != null && !Qa.IsActive && !Qa.HasPendingReload)
                .Value("QA source", () => Qa?.SourceProfile == null ? "No QA copy" :
                    Qa.SourceProfile.SubjectId + " / " + Qa.SourceSnapshotId)
                .When(() => Qa != null && (Qa.IsActive || Qa.HasPendingReload))
                .Control(new DebugButton("Exit player copy", token => ExecuteAsync(ExitPlayerAsync, token), true))
                .When(() => CanUseLookup() && !_isBusy && Qa != null && Qa.IsActive &&
                    !Qa.IsBusy && !Qa.HasPendingReload && CanLoadProgress())
                .Control(new DebugButton("Retry player copy", token => ExecuteAsync(RetryPlayerAsync, token)))
                .When(() => CanUseLookup() && !_isBusy && Qa != null && !Qa.IsBusy && Qa.HasPendingReload)
                .Value("Result", () => _message)
                .When(() => !string.IsNullOrEmpty(_message))
                .Build();
        }

        private GamePlayerProgressQaLookupService Lookup =>
            _services.TryGetShared<GamePlayerProgressQaLookupService>();
        private GamePlayerProgressQaSessionService Qa =>
            _services.TryGetShared<GamePlayerProgressQaSessionService>();

        private bool CanUseLookup()
            => _services.TryGetApplication<GameRuntimeOptions>()?.IsDiagnosticsEnabled == true;

        private void SetLookupPlayerId(string playerId)
        {
            if (!CanUseLookup() || Lookup == null)
            {
                throw new InvalidOperationException("QA lookup requires Diagnostics and its service.");
            }
            Lookup.SetPlayerId(playerId);
            RefreshCandidates();
        }

        private bool HasCandidates()
        {
            RefreshCandidates();
            return _selectedObservation?.Status == PlayerProgressCloudReadStatus.ObservedCandidates;
        }

        private IReadOnlyList<string> CandidateLabels()
        {
            RefreshCandidates();
            return _candidateLabels;
        }

        private void RefreshCandidates()
        {
            PlayerProgressCloudReadResult result = Lookup?.Result;
            if (ReferenceEquals(result, _selectedObservation))
            {
                return;
            }
            _selectedObservation = result;
            _candidateIndex = 0;
            List<string> labels = new List<string> { "Choose a snapshot" };
            if (result?.Status == PlayerProgressCloudReadStatus.ObservedCandidates)
            {
                foreach (PlayerProgressCloudCandidate candidate in result.Candidates)
                {
                    labels.Add(candidate.Snapshot.Id + " / " + candidate.Snapshot.Sections.Count + " sections");
                }
            }
            _candidateLabels = labels.AsReadOnly();
        }

        private void SelectCandidate(int index)
        {
            RefreshCandidates();
            if (index < 0 || index >= _candidateLabels.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            _candidateIndex = index;
        }

        private async Task FetchPlayerAsync(CancellationToken token)
        {
            if (!CanUseLookup() || Lookup == null)
            {
                throw new InvalidOperationException("QA lookup requires Diagnostics and its service.");
            }
            await Lookup.FetchAsync(token);
            RefreshCandidates();
            _message = Lookup.Message;
        }

        private async Task ApplyPlayerAsync(CancellationToken token)
        {
            if (!CanUseLookup() || !CanLoadProgress() || !HasCandidates() || _candidateIndex <= 0 || Qa == null)
            {
                throw new InvalidOperationException("Fetch and explicitly choose a player snapshot before applying.");
            }
            PlayerProgressCloudReadResult result = _selectedObservation;
            PlayerProgressSnapshot snapshot = result.Candidates[_candidateIndex - 1].Snapshot;
            await Qa.EnterAsync(_services.GetApplication<IApplicationRouteRestart>(), result.Profile, snapshot, token);
            _message = "Player copy loaded locally through Init.";
        }

        private async Task ExitPlayerAsync(CancellationToken token)
        {
            if (!CanUseLookup() || !CanLoadProgress() || Qa == null)
            {
                throw new InvalidOperationException("QA exit requires a ready route and Diagnostics.");
            }
            await Qa.ExitAsync(_services.GetApplication<IApplicationRouteRestart>(), token);
            _message = "Previous player profile restored through Init.";
        }

        private async Task RetryPlayerAsync(CancellationToken token)
        {
            if (!CanUseLookup() || Qa == null || !Qa.HasPendingReload)
            {
                throw new InvalidOperationException("There is no QA transition to retry.");
            }
            await Qa.RetryAsync(token);
            _message = "Player copy transition recovered.";
        }

        private string ProfileLabel()
        {
            GamePlayerProgressService progress = _services.TryGetShared<GamePlayerProgressService>();
            if (progress == null || !progress.IsOpen)
            {
                return "No active player session";
            }
            PlayerProgressProfile profile = progress.Session.Profile;
            return $"{profile.Kind} / {profile.EnvironmentId} / {profile.Authority}\n{profile.SubjectId}";
        }

        private string StatusLabel()
        {
            GamePlayerProgressLoadFlow flow = _services.TryGetShared<GamePlayerProgressLoadFlow>();
            if (_isBusy || flow != null && flow.IsBusy)
            {
                return "Working";
            }
            if (flow != null && flow.HasPendingReload)
            {
                return "Load interrupted — retry required";
            }
            GamePlayerProgressService progress = _services.TryGetShared<GamePlayerProgressService>();
            return progress == null || !progress.IsOpen ? "Unavailable" :
                progress.CanEditData ? "Ready" : "Busy";
        }

        private string UnsavedLabel()
        {
            GamePlayerProgressService progress = _services.TryGetShared<GamePlayerProgressService>();
            return progress == null || !progress.IsOpen ? "Unavailable" :
                progress.Session.IsDirty ? "Yes" : "No";
        }

        private bool CanSaveProgress()
        {
            GameRuntimeOptions options = _services.TryGetApplication<GameRuntimeOptions>();
            GamePlayerProgressService progress = _services.TryGetShared<GamePlayerProgressService>();
            return !_isBusy && options != null && options.IsDiagnosticsEnabled &&
                progress != null && progress.CanEditData;
        }

        private async Task SaveAsync(CancellationToken token)
        {
            GameRuntimeOptions options = _services.TryGetApplication<GameRuntimeOptions>();
            if (options == null || !options.IsDiagnosticsEnabled)
            {
                throw new InvalidOperationException("Progress saving requires Diagnostics.");
            }
            PlayerProgressCommitResult result =
                await _services.GetShared<GamePlayerProgressService>().SaveAsync(token);
            if (!result.Success)
            {
                throw new InvalidOperationException("Local save was not completed: " + result.Status);
            }
            _message = "Progress saved locally.";
        }

        private async Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationToken token)
        {
            if (_isBusy)
            {
                throw new InvalidOperationException("A progress action is already running.");
            }
            _isBusy = true;
            _message = "Working...";
            try
            {
                await action(token);
            }
            catch (OperationCanceledException)
            {
                _message = "Cancelled. Check the current status before retrying.";
                throw;
            }
            catch (Exception exception)
            {
                _message = exception.Message;
                throw;
            }
            finally
            {
                _isBusy = false;
            }
        }

        private bool CanLoadProgress()
        {
            GameRuntimeOptions options = _services.TryGetApplication<GameRuntimeOptions>();
            GamePlayerProgressLoadFlow flow = _services.TryGetShared<GamePlayerProgressLoadFlow>();
            GamePlayerProgressService progress = _services.TryGetShared<GamePlayerProgressService>();
            IApplicationRouteNavigator routes = _services.TryGetApplication<IApplicationRouteNavigator>();
            return options != null && options.IsDiagnosticsEnabled && flow != null &&
                !flow.IsBusy && !flow.HasPendingReload && progress != null && progress.IsOpen &&
                routes != null && routes.CurrentRoute != null && !routes.IsNavigating &&
                _services.TryGetApplication<IApplicationRouteRestart>() != null;
        }

        private bool CanRetryProgress()
        {
            GameRuntimeOptions options = _services.TryGetApplication<GameRuntimeOptions>();
            GamePlayerProgressLoadFlow flow = _services.TryGetShared<GamePlayerProgressLoadFlow>();
            return options != null && options.IsDiagnosticsEnabled && flow != null &&
                !flow.IsBusy && flow.HasPendingReload;
        }

        private async Task LoadProgressAsync(CancellationToken token)
        {
            if (!CanLoadProgress())
            {
                throw new InvalidOperationException("Progress loading requires Diagnostics and a ready player session.");
            }
            await _services.TryGetShared<GamePlayerProgressLoadFlow>().LoadSavedAsync(
                _services.TryGetApplication<IApplicationRouteRestart>(), token);
            _message = "Saved progress loaded; the play session was rebuilt.";
        }

        private async Task RetryProgressAsync(CancellationToken token)
        {
            if (!CanRetryProgress())
            {
                throw new InvalidOperationException("There is no progress load available to retry.");
            }
            await _services.TryGetShared<GamePlayerProgressLoadFlow>().RetryAsync(token);
            _message = "Progress load recovered.";
        }

        private bool CanImportLegacy()
        {
            GameRuntimeOptions options = _services.TryGetApplication<GameRuntimeOptions>();
            IApplicationRouteNavigator routes = _services.TryGetApplication<IApplicationRouteNavigator>();
            GamePlayerProgressService progress = _services.TryGetShared<GamePlayerProgressService>();
            PlayerProgressLegacyImport legacy = _services.TryGetShared<PlayerProgressLegacyImport>();
            return options != null && options.IsDiagnosticsEnabled && legacy != null && legacy.HasImporters &&
                routes != null && routes.CurrentRoute != null &&
                routes.CurrentRoute.Id == "menu" && !routes.IsNavigating && progress != null && progress.CanEditData &&
                progress.Session.Revision == 1 && progress.Session.DurableCheckpoint.Revision == 1;
        }

        private async Task ImportLegacyAsync(CancellationToken token)
        {
            if (!CanImportLegacy())
            {
                throw new InvalidOperationException("Import requires Diagnostics and an untouched guest at Menu.");
            }
            await _services.TryGetShared<PlayerProgressLegacyImport>().ImportAsync(true, token);
            _message = "Legacy data imported into this guest profile; originals retained.";
        }
    }
}
