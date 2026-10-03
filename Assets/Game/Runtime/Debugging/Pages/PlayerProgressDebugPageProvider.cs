using System;
using System.Threading;
using System.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Configuration;
using Game.Gameplay;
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
                    "Imports old mission saves into this untouched guest. Original files are retained.")
                .When(() => !_isBusy && CanImportLegacy())
                .Value("Result", () => _message)
                .When(() => !string.IsNullOrEmpty(_message))
                .Build();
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
            return options != null && options.IsDiagnosticsEnabled && routes != null && routes.CurrentRoute != null &&
                routes.CurrentRoute.Id == "menu" && !routes.IsNavigating && progress != null && progress.CanEditData &&
                progress.Session.Revision == 1 && progress.Session.DurableCheckpoint.Revision == 1;
        }

        private async Task ImportLegacyAsync(CancellationToken token)
        {
            if (!CanImportLegacy())
            {
                throw new InvalidOperationException("Import requires Diagnostics and an untouched guest at Menu.");
            }
            await _services.TryGetShared<MissionLegacyProgressImporter>().ImportAsync(true, token);
            _message = "Legacy data imported into this guest profile; originals retained.";
        }
    }
}
