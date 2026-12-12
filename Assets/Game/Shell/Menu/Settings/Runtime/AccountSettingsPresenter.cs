using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Game.ApplicationRouting;
using CloudState = Game.Persistent.GamePlayerCloudProgressSnapshot.State;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;

namespace Game.Settings
{
    internal sealed class AccountSettingsPresenter : Presenter<IAccountSettingsView>
    {
        private readonly GamePlayerAccountService _accounts;
        private readonly ILocalizationService _localization;
        private readonly GamePlayerCloudProgressService _cloud;
        private readonly IApplicationRouteRestart _routes;
        private readonly TimeSpan _observationInterval;
        private CancellationTokenSource _visible;
        private CancellationTokenSource _attempt;
        private bool _isOpen;
        private bool _isAttached;

        internal AccountSettingsPresenter(IAccountSettingsView view, GamePlayerAccountService accounts,
            ILocalizationService localization, GamePlayerCloudProgressService cloud = null,
            IApplicationRouteRestart routes = null, AccountObservationConfig observation = null) : base(view)
        {
            _observationInterval = (observation ?? new AccountObservationConfig()).Interval;
            _accounts = accounts;
            _cloud = cloud;
            _routes = routes;
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        }

        protected override void OnInitialize() => View.SetPanelOpen(false);

        protected override void OnActivate()
        {
            View.OpenRequested += Open;
            View.BackRequested += Back;
            View.SignInRequested += SignIn;
            View.SignOutRequested += SignOut;
            View.CloudActionRequested += CloudAction;
            _localization.LocaleChanged += LocaleChanged;
            _isAttached = true;
            View.SetPanelOpen(false);
        }

        protected override void OnDeactivate()
        {
            _isAttached = false;
            View.OpenRequested -= Open;
            View.BackRequested -= Back;
            View.SignInRequested -= SignIn;
            View.SignOutRequested -= SignOut;
            View.CloudActionRequested -= CloudAction;
            _localization.LocaleChanged -= LocaleChanged;
            Back();
        }

        protected override void OnDispose()
        {
            StopObservation();
            _attempt?.Cancel();
        }

        private void Open()
        {
            if (_isOpen)
            {
                return;
            }
            _isOpen = true;
            _visible = new CancellationTokenSource();
            View.SetPanelOpen(true);
            View.ClearProviders();
            Refresh();
            _ = ObserveAsync(_visible.Token);
        }

        private void Back()
        {
            _isOpen = false;
            _attempt?.Cancel();
            StopObservation();
            View.SetPanelOpen(false);
        }

        private void StopObservation()
        {
            _visible?.Cancel();
            _visible?.Dispose();
            _visible = null;
        }

        private async Task ObserveAsync(CancellationToken token)
        {
            try
            {
                // Only while this panel is visible. SDK expiry/late cleanup have no domain Changed event.
                while (!token.IsCancellationRequested)
                {
                    await Task.Delay(_observationInterval, token);
                    if (_isAttached && _isOpen && !token.IsCancellationRequested)
                    {
                        Refresh();
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception)
            {
                if (_isAttached && _isOpen && !token.IsCancellationRequested)
                {
                    View.SetStatus(Text("ui.account.failed"));
                }
            }
        }

        private void SignIn(string id) => Run(token => _accounts.SignInAsync(id, token));
        private void SignOut() => Run(token => _accounts.SignOutAsync(token));

        private void CloudAction(string id)
        {
            if (id == "cancel")
            {
                _accounts?.CancelSignIn();
                _attempt?.Cancel();
                Refresh();
                return;
            }
            if (id == "restore")
            {
                Run(token => _accounts.RetryRestoreAsync(token));
                return;
            }
            if (_cloud == null)
            {
                return;
            }
            switch (id)
            {
                case "local": Run(token => _cloud.SaveLocalAsync(token)); break;
                case "save": Run(token => _cloud.SaveAsync(token)); break;
                case "load": Run(token => _cloud.RequestLoadAsync(token)); break;
                case "confirm": Run(token => _cloud.ConfirmLoadAsync(_routes, token)); break;
                case "later": Run(token => _cloud.DeferAsync(token)); break;
                case "initial": Run(token => _cloud.ConfirmInitialSaveAsync(_routes, token)); break;
                case "check": Run(token => _cloud.CheckAsync(token)); break;
                case "recover": Run(token => _cloud.RetryRecoveryAsync(token)); break;
            }
        }

        private async void Run(Func<CancellationToken, Task> command)
        {
            if (_accounts == null || _attempt != null || !_isOpen)
            {
                return;
            }
            CancellationTokenSource visible = _visible;
            CancellationTokenSource attempt = new CancellationTokenSource();
            _attempt = attempt;
            try
            {
                Task pending = command(attempt.Token);
                Refresh();
                await pending;
            }
            catch (Exception)
            {
                if (_isAttached && _isOpen && ReferenceEquals(_visible, visible) && !attempt.IsCancellationRequested)
                {
                    View.SetStatus(Text("ui.account.failed"));
                }
            }
            finally
            {
                if (ReferenceEquals(_attempt, attempt))
                {
                    _attempt = null;
                }
                attempt.Dispose();
                if (_isAttached && _isOpen && ReferenceEquals(_visible, visible))
                {
                    Refresh();
                }
            }
        }

        private void LocaleChanged(string _) => Refresh();

        private void Refresh()
        {
            if (!_isOpen)
            {
                return;
            }
            if (_accounts == null)
            {
                View.SetStatus(Text("ui.account.unavailable"));
                View.SetSignOut(Text("ui.account.sign_out"), false);
                return;
            }
            GamePlayerAccountSnapshot snapshot = _accounts.Capture();
            GamePlayerCloudProgressSnapshot cloud = _cloud?.Capture();
            View.SetStatus(Text("ui.account.title") + "\n" + DescribeIdentity(snapshot) + "\n" +
                Text(snapshot.MessageKey));
            View.SetSignOut(Text("ui.account.sign_out"), snapshot.CanSignOut);
            RefreshProviders(snapshot);
            View.SetCloudAction("restore", Text("ui.account.retry_restore"), snapshot.CanRetryRestore,
                snapshot.CanRetryRestore);
            View.SetCloudAction("cancel", Text("ui.cloud.cancel"), snapshot.IsBusy && snapshot.Session == null, true);
            if (cloud != null)
            {
                RefreshCloud(snapshot, cloud);
            }
        }

        private string DescribeIdentity(GamePlayerAccountSnapshot snapshot)
        {
            string identity = snapshot.Session == null ? Text("ui.account.guest") :
                Text("ui.account.player_id") + ": " + snapshot.Session.SubjectId;
            if (snapshot.Session != null)
            {
                foreach (GameLoginProviderSelection.Choice choice in snapshot.Choices)
                {
                    if (choice.ProviderId == snapshot.Session.ProviderId)
                    {
                        return choice.DisplayName + " · " + identity;
                    }
                }
            }
            return identity;
        }

        private void RefreshProviders(GamePlayerAccountSnapshot snapshot)
        {
            foreach (GameLoginProviderSelection.Choice choice in snapshot.Choices)
            {
                string label = choice.DisplayName;
                if (!choice.CanSignIn)
                {
                    label += "\n" + choice.Availability.Reason;
                }
                View.SetProvider(choice.ProviderId, label,
                    choice.CanSignIn && !snapshot.IsBusy && snapshot.Session == null && !snapshot.CanSignOut);
            }
            View.SetProvidersVisible(snapshot.Session == null && !snapshot.CanSignOut && !snapshot.IsRestoring);
        }

        private void RefreshCloud(GamePlayerAccountSnapshot snapshot, GamePlayerCloudProgressSnapshot cloud)
        {
            bool idle = !snapshot.IsBusy && !cloud.IsBusy;
            bool needsDecision = cloud.Status == CloudState.AwaitingLoad || cloud.Status == CloudState.Empty;
            View.SetProgress(Text("ui.cloud.local_title") + "\n" + Text(cloud.LocalMessageKey),
                Text("ui.cloud.title") + "\n" + Text(cloud.MessageKey),
                Text(cloud.Status == CloudState.Empty ? "ui.cloud.first_save_detail" : "ui.cloud.load_detail"),
                needsDecision);
            bool authenticated = snapshot.Session != null;
            View.SetCloudAction("local", Text("ui.cloud.local"), true, idle);
            View.SetCloudAction("save", Text("ui.cloud.save"), authenticated, idle && cloud.CanSave);
            View.SetCloudAction("load", Text("ui.cloud.load"), authenticated &&
                (cloud.Status == CloudState.Deferred || cloud.Status == CloudState.Ready), idle);
            View.SetCloudAction("confirm", Text("ui.cloud.confirm"),
                cloud.Status == CloudState.AwaitingLoad, idle && _routes != null);
            View.SetCloudAction("later", Text("ui.cloud.later"), cloud.Status == CloudState.AwaitingLoad, idle);
            View.SetCloudAction("initial", Text("ui.cloud.initial"), cloud.Status == CloudState.Empty,
                idle && _routes != null);
            View.SetCloudAction("check", Text("ui.cloud.check"), authenticated &&
                (cloud.Status == CloudState.Unknown || cloud.Status == CloudState.Unavailable ||
                 cloud.Status == CloudState.Conflict ||
                 cloud.Status == CloudState.UploadLimit || cloud.Status == CloudState.ReadLimit), idle);
            View.SetCloudAction("recover", Text("ui.cloud.retry"), cloud.Status == CloudState.Recovery, idle);
        }

        private string Text(string key) => _localization.Get(key, key);
    }
}
