using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Debugging.Tests;
using Game.Gameplay;
using Game.Persistent;
using Game.Settings;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;
using CloudState = Game.Persistent.GamePlayerCloudProgressSnapshot.State;
using NUnit.Framework;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using Unity.Services.Core.Editor.Environments;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.PlayerProgress.Tests
{
    // External integration probe only; never a default suite or a gameplay authentication implementation.
    public sealed class UnityCloudSaveSandboxTests
    {
        private const string ProjectId = "3abd7f24-235b-4bfa-a18f-135a09c76b52";
        private const string EnvironmentName = "sandbox";
        private const string ProfileA = "playerprogress-p1-a";
        private const string ProfileB = "playerprogress-p1-b";
        private const string StartSceneKey = "UnityArchitect.Tests.CloudSaveSandbox.StartScene";
        private const string OwnershipKey = "UnityArchitect.Tests.CloudSaveSandbox.Active";
        private const string CasKey = "ua_p1_progress_cas";
        private const string CreateKey = "ua_p1_progress_create_probe";
        private const string CandidateLeftKey = "ua_p1_candidate_left_v1";
        private const string CandidateRightKey = "ua_p1_candidate_right_v1";
        private const double TimeoutSeconds = 120;
        private Task _pending;
        private IAuthenticationService _authentication;
        private bool _setupRefused;
        private bool _stopRequested;
        private string _playerA;
        private bool _isCandidateProbe;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _setupRefused = true;
            Assert.That(Application.isPlaying, Is.False);
            Assert.That(Application.cloudProjectId, Is.EqualTo(ProjectId), "Refusing a different UGS project.");
            UnityRuntimeDebugHostPlayModeTests.AssertRunnerScene();
            Assert.That(SessionState.GetBool(OwnershipKey, false), Is.False,
                "An earlier probe did not finish cleanup; inspect it before another run.");

            // Inspect presence only; never include Editor credentials in assertion or log output.
            bool hasEditorAccessToken = !string.IsNullOrEmpty(CloudProjectSettings.accessToken);
            Assert.That(hasEditorAccessToken, Is.True,
                "Unity Editor has no Services access token. Sign in to this Editor and verify project access " +
                "before retrying; no environment request, player sign-in or cloud write was started.");

            // Verify the server-side environment exists without changing the Dashboard/Editor selection.
            yield return AwaitOperation(EnvironmentsApi.Instance.RefreshAsync(), "List project environments");
            IReadOnlyCollection<EnvironmentInfo> environments = EnvironmentsApi.Instance.Environments;
            Assert.That(environments, Is.Not.Null,
                "Unity Services Editor did not provide an environment list although an Editor access token " +
                "was present before refresh. Check Services token exchange, project access and connectivity; " +
                "no player sign-in or cloud write was started.");
            bool found = false;
            foreach (EnvironmentInfo environment in environments)
            {
                found |= environment.Name == EnvironmentName;
            }
            Assert.That(found, Is.True, "The linked project must contain sandbox before any sign-in.");

            SessionState.SetString(StartSceneKey, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(OwnershipKey, true);
            _setupRefused = false;
            EditorSceneManager.playModeStartScene = null;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "CloudSaveSandboxProbe";
        }

        [UnityTest]
        [Category("LiveSandbox")]
        [Explicit("External UGS writes: two synthetic Cloud Save keys on the existing sandbox test account A.")]
        public IEnumerator CloudSave_WhenSandboxAuthorized_VerifiesLocksAndCreationBoundary()
        {
            yield return new EnterPlayMode();
            Assert.That(Application.cloudProjectId, Is.EqualTo(ProjectId));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            Assert.That(SceneManager.GetActiveScene().GetRootGameObjects(), Is.Empty);
            Assert.That(UnityServices.State, Is.EqualTo(ServicesInitializationState.Uninitialized));
            InitializationOptions options = new InitializationOptions()
                .SetEnvironmentName(EnvironmentName).SetProfile(ProfileA);
            yield return AwaitOperation(UnityServices.InitializeAsync(options), "Initialize sandbox");
            _authentication = AuthenticationService.Instance;
            Assert.That(_authentication.Profile, Is.EqualTo(ProfileA));
            Assert.That(_authentication.SessionTokenExists, Is.True, "Restore only: no new test account.");
            yield return AwaitOperation(
                _authentication.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false }), "Restore A");
            _playerA = _authentication.PlayerId;
            Assert.That(_authentication.IsAuthorized, Is.True);
            yield return AwaitOperation(VerifyCloudAsync(), "Cloud Save contract probe");
        }

        [UnityTest]
        [Category("LiveSandbox")]
        [Explicit("External UGS writes: two new synthetic candidate keys on existing sandbox account A.")]
        public IEnumerator CloudSave_WhenCandidatesCompete_PreservesBothAndReconcilesReadBack()
        {
            yield return new EnterPlayMode();
            _isCandidateProbe = true;
            Assert.That(Application.cloudProjectId, Is.EqualTo(ProjectId));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            Assert.That(SceneManager.GetActiveScene().GetRootGameObjects(), Is.Empty);
            Assert.That(UnityServices.State, Is.EqualTo(ServicesInitializationState.Uninitialized));
            InitializationOptions options = new InitializationOptions()
                .SetEnvironmentName(EnvironmentName).SetProfile(ProfileA);
            yield return AwaitOperation(UnityServices.InitializeAsync(options), "Initialize sandbox");
            _authentication = AuthenticationService.Instance;
            Assert.That(_authentication.Profile, Is.EqualTo(ProfileA));
            Assert.That(_authentication.SessionTokenExists, Is.True, "Restore only: no new test account.");
            yield return AwaitOperation(
                _authentication.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false }), "Restore A");
            _playerA = _authentication.PlayerId;
            Assert.That(_authentication.IsAuthorized, Is.True);
            yield return AwaitOperation(VerifyCandidatesAsync(), "Cloud Save candidate probe");
        }

        [UnityTest]
        [Category("LiveSandbox")]
        [Explicit("Real sandbox Game save/load acceptance; retains this run's new candidate on account A.")]
        public IEnumerator CloudSave_WhenGameDataRestored_VerifiesWholeSnapshotAndAccountIsolation()
        {
            yield return new EnterPlayMode();
            Assert.That(Application.cloudProjectId, Is.EqualTo(ProjectId));
            Assert.That(UnityServices.State, Is.EqualTo(ServicesInitializationState.Uninitialized));
            yield return AwaitOperation(UnityServices.InitializeAsync(new InitializationOptions()
                .SetEnvironmentName(EnvironmentName).SetProfile(ProfileA)), "Initialize acceptance sandbox");
            _authentication = AuthenticationService.Instance;
            Assert.That(_authentication.SessionTokenExists, Is.True, "Restore only: missing test A credentials.");
            yield return AwaitOperation(_authentication.SignInAnonymouslyAsync(
                new SignInOptions { CreateAccount = false }), "Restore acceptance A");
            _playerA = _authentication.PlayerId;
            yield return AwaitOperation(VerifyGameAcceptanceAsync(), "Game save/load acceptance");
        }

        private async Task VerifyGameAcceptanceAsync()
        {
            await EnvironmentsApi.Instance.RefreshAsync();
            string environmentId = null;
            foreach (EnvironmentInfo environment in EnvironmentsApi.Instance.Environments)
            {
                if (environment.Name == EnvironmentName)
                {
                    environmentId = environment.Id.ToString();
                }
            }
            Assert.That(environmentId, Is.Not.Null);
            AcceptanceDispatcher dispatcher = new AcceptanceDispatcher();
            UnityCloudSaveProgressSession cloud = new UnityCloudSaveProgressSession(_authentication,
                dispatcher, ProjectId, environmentId, new UnityCloudSaveCapacityOptions());
            AcceptanceLocal local = null;
            try
            {
                PlayerProgressCloudReadResult initial = await ReadAcceptanceAsync(cloud);
                Assert.That(initial.Status, Is.EqualTo(PlayerProgressCloudReadStatus.ObservedEmpty),
                    "Refusing existing progress candidates; no reset or overwrite is authorized.");
                local = await AcceptanceLocal.CreateAsync(cloud, Identity(environmentId));
                await local.Service.CheckAsync();
                Assert.That(local.Service.Capture().Status, Is.EqualTo(CloudState.Empty));
                await local.SetDataAsync(12, 250, "vi");
                EnsureActive();
                await local.Service.ConfirmInitialSaveAsync(local.Routes);
                PlayerProgressCheckpoint attempted = local.Context.Owner.Session.DurableCheckpoint;
                string ownedCandidate = attempted.PendingUpload?.CandidateId ?? attempted.CloudReference?.CandidateId;
                if (ownedCandidate != null)
                {
                    SessionState.SetString("UnityArchitect.Tests.CloudSaveAcceptance.Candidate", ownedCandidate);
                }
                Assert.That(local.Service.Capture().Status, Is.EqualTo(CloudState.Ready),
                    "Initial save did not settle; do not retry creation.");
                PlayerProgressCloudReference first = local.Context.Owner.Session.DurableCheckpoint.CloudReference;
                Assert.That(first, Is.Not.Null);
                // Retain only non-secret ownership metadata; do not log player IDs or payloads.
                SessionState.SetString("UnityArchitect.Tests.CloudSaveAcceptance.Candidate", first.CandidateId);
                await local.SetDataAsync(19, 410, "ja");
                EnsureActive();
                await local.Service.SaveAsync();
                Assert.That(local.Service.Capture().Status, Is.EqualTo(CloudState.Ready));
                PlayerProgressSnapshot expected = local.Context.Owner.Session.DurableCheckpoint.Snapshot;
                PlayerProgressCloudReference saved = local.Context.Owner.Session.DurableCheckpoint.CloudReference;
                Assert.That(saved.CandidateId, Is.EqualTo(first.CandidateId));
                Assert.That(saved.WriteLock, Is.Not.EqualTo(first.WriteLock));
                await local.CloseAsync();
                local = null;
                await cloud.CloseAsync();

                EnsureActive();
                _authentication.SignOut();
                _authentication.SwitchProfile(ProfileB);
                Assert.That(_authentication.SessionTokenExists, Is.True, "Restore only: missing test B credentials.");
                await _authentication.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false });
                Assert.That(_authentication.PlayerId != _playerA, Is.True);
                cloud = new UnityCloudSaveProgressSession(_authentication, dispatcher,
                    ProjectId, environmentId, new UnityCloudSaveCapacityOptions());
                PlayerProgressCloudReadResult other = await ReadAcceptanceAsync(cloud);
                Assert.That(other.Status == PlayerProgressCloudReadStatus.ObservedEmpty ||
                    other.Status == PlayerProgressCloudReadStatus.ObservedCandidates, Is.True);
                foreach (PlayerProgressCloudCandidate candidate in other.Candidates)
                {
                    Assert.That(candidate.Reference.CandidateId == saved.CandidateId, Is.False,
                        "B must not expose A's candidate.");
                }
                await cloud.CloseAsync();
                EnsureActive();
                _authentication.SignOut();
                _authentication.SwitchProfile(ProfileA);
                await _authentication.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false });
                Assert.That(_authentication.PlayerId == _playerA, Is.True);
                cloud = new UnityCloudSaveProgressSession(_authentication, dispatcher,
                    ProjectId, environmentId, new UnityCloudSaveCapacityOptions());
                // A fresh Context has a separate directory; old Context disposal removed only its test files.
                local = await AcceptanceLocal.CreateAsync(cloud, Identity(environmentId));
                await local.Service.CheckAsync();
                Assert.That(local.Service.Capture().Status, Is.EqualTo(CloudState.AwaitingLoad));
                Assert.That(local.Settings.LanguageCode, Is.EqualTo("en"));
                await local.Service.DeferAsync();
                EnsureActive();
                await local.Service.SaveAsync();
                Assert.That(local.Service.Capture().Status, Is.EqualTo(CloudState.Deferred));
                Assert.That(local.Settings.LanguageCode, Is.EqualTo("en"));
                await local.Service.RequestLoadAsync();
                await local.Service.ConfirmLoadAsync(local.Routes);
                Assert.That(local.Service.Capture().Status, Is.EqualTo(CloudState.Ready));
                PlayerProgressSnapshot restored = local.Context.Owner.Session.DurableCheckpoint.Snapshot;
                AssertSnapshot(expected, restored);
                Assert.That(local.Settings.LanguageCode, Is.EqualTo("ja"));
                Assert.That(local.Settings.MasterVolume, Is.EqualTo(0.21f));
                Assert.That(local.Settings.MusicVolume, Is.EqualTo(0.32f));
                Assert.That(local.Settings.SoundVolume, Is.EqualTo(0.43f));
                Assert.That(local.Settings.QualityPresetId, Is.EqualTo("high"));
                Assert.That(local.Settings.VibrationEnabled, Is.True);
                Assert.That(local.Context.Owner.Session.Read(MissionProgressDefinitions.Results).LastSequence,
                    Is.EqualTo(19));
                Assert.That(local.Context.Owner.Session.Read(MissionProgressDefinitions.Rewards).CoinBalance,
                    Is.EqualTo(410));
                EnsureActive();
                await local.Service.SaveAsync();
                PlayerProgressCloudReadResult final = await ReadAcceptanceAsync(cloud);
                Assert.That(final.Status, Is.EqualTo(PlayerProgressCloudReadStatus.ObservedCandidates));
                Assert.That(final.Candidates.Count, Is.EqualTo(1));
                Assert.That(final.Candidates[0].Reference.CandidateId, Is.EqualTo(saved.CandidateId));
                Assert.That(final.Candidates[0].Reference.ContentHash, Is.EqualTo(saved.ContentHash));
                Assert.That(final.Candidates[0].Reference.WriteLock, Is.EqualTo(saved.WriteLock),
                    "Restore, defer and unchanged save must not write cloud.");
                local.Synchronizer.Dispose();
                await local.Service.CloseAsync();
                await local.Context.RestartAsync();
                local.Reconnect(cloud, Identity(environmentId));
                await local.Service.CheckAsync();
                Assert.That(local.Service.Capture().Status, Is.EqualTo(CloudState.Ready),
                    "An accepted unchanged cloud snapshot must not prompt again after local restart.");
                AssertSnapshot(expected, local.Context.Owner.Session.DurableCheckpoint.Snapshot);
                Debug.Log("[CloudSaveAcceptance] PASS: initial/update save, full data restore, consent, " +
                    "A/B isolation, auth restore and local restart. Route/UI verified separately.");
            }
            finally
            {
                if (local != null)
                {
                    await local.CloseAsync();
                }
                await cloud.CloseAsync();
            }
        }

        private static void AssertSnapshot(PlayerProgressSnapshot expected, PlayerProgressSnapshot actual)
        {
            Assert.That(actual.Sections.Count, Is.EqualTo(expected.Sections.Count));
            foreach (PlayerProgressSection section in expected.Sections)
            {
                PlayerProgressSection match = null;
                foreach (PlayerProgressSection candidate in actual.Sections)
                {
                    if (candidate.Id == section.Id)
                    {
                        match = candidate;
                        break;
                    }
                }
                Assert.That(match, Is.Not.Null, "Missing registered section.");
                Assert.That(match.SchemaVersion, Is.EqualTo(section.SchemaVersion));
                Assert.That(match.CopyPayload(), Is.EqualTo(section.CopyPayload()));
            }
        }

        private PlayerAuthenticationSession Identity(string environmentId)
            => new PlayerAuthenticationSession("ugs/" + ProjectId, environmentId,
                _authentication.PlayerId, "sandbox.restore");

        private async Task<PlayerProgressCloudReadResult> ReadAcceptanceAsync(UnityCloudSaveProgressSession cloud)
        {
            EnsureActive();
            Assert.That(cloud.TryCapture(out IPlayerProgressCloudReadOperation read), Is.True);
            try
            {
                return await read.ReadAsync();
            }
            finally
            {
                await read.CloseAsync();
            }
        }

        private sealed class AcceptanceLocal
        {
            internal GamePlayerProgressIntegrationTests.Context Context;
            internal GameSettings Settings;
            internal GameSettingsProgressSynchronizer Synchronizer;
            internal GamePlayerCloudProgressService Service;
            internal readonly GamePlayerCloudProgressTests.Routes Routes = new GamePlayerCloudProgressTests.Routes();
            private GameSettingsDefaults _defaults;

            internal static async Task<AcceptanceLocal> CreateAsync(UnityCloudSaveProgressSession cloud,
                PlayerAuthenticationSession identity)
            {
                AcceptanceLocal local = new AcceptanceLocal();
                local._defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
                SerializedObject serialized = new SerializedObject(local._defaults);
                serialized.FindProperty("languageCode").stringValue = "en";
                serialized.ApplyModifiedPropertiesWithoutUndo();
                local.Context = await GamePlayerProgressIntegrationTests.Context.CreateAsync(true,
                    catalog => catalog.Register(GameSettingsProgressDefinition.Definition, false));
                local.Settings = new GameSettings(local._defaults);
                local.Reconnect(cloud, identity);
                return local;
            }

            internal void Reconnect(UnityCloudSaveProgressSession cloud, PlayerAuthenticationSession identity)
            {
                // Authentication is actually restored by the SDK; the test bridge exposes that captured subject.
                GamePlayerCloudProgressTests.Authentication authentication =
                    new GamePlayerCloudProgressTests.Authentication { CurrentSession = identity };
                Synchronizer = new GameSettingsProgressSynchronizer(Settings, Context.Owner);
                Synchronizer.Activate();
                Service = new GamePlayerCloudProgressService(authentication, cloud, cloud, Context.Owner,
                    new GamePlayerProgressLoadFlow(Context.Owner), Context.Save);
            }

            internal async Task SetDataAsync(long sequence, int coins, string language)
            {
                Settings.SetLanguageCode(language);
                Settings.SetMasterVolume(0.21f);
                Settings.SetMusicVolume(0.32f);
                Settings.SetSoundVolume(0.43f);
                Settings.SetQualityPresetId("high");
                Settings.SetVibrationEnabled(true);
                PlayerProgressDraft draft = Context.Owner.Session.BeginEdit();
                draft.Set(MissionProgressDefinitions.Results, new MissionResultData { LastSequence = sequence });
                draft.Set(MissionProgressDefinitions.Rewards,
                    new MissionRewardData { CoinBalance = coins, LastClaimedSequence = sequence });
                Assert.That((await Context.Owner.CommitAsync(Context.Owner.Session, draft, false)).Success, Is.True);
            }

            internal async Task CloseAsync()
            {
                Synchronizer?.Dispose();
                if (Service != null)
                {
                    await Service.CloseAsync();
                }
                if (Context != null)
                {
                    await Context.DisposeAsync();
                }
                UnityEngine.Object.DestroyImmediate(_defaults);
            }
        }

        private sealed class AcceptanceDispatcher : IMainThreadDispatcher
        {
            private readonly SynchronizationContext _context = SynchronizationContext.Current;
            private readonly int _thread = Thread.CurrentThread.ManagedThreadId;
            public bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _thread;
            public bool TryPost(Action action)
            {
                _context.Post(_ => action(), null);
                return true;
            }
            public void Post(Action action) => TryPost(action);
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
                => InvokeAsync(() => { action(); return true; }, cancellationToken);
            public Task<TValue> InvokeAsync<TValue>(Func<TValue> function,
                CancellationToken cancellationToken = default)
            {
                TaskCompletionSource<TValue> result = new TaskCompletionSource<TValue>();
                void Run()
                {
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.TrySetResult(function());
                    }
                    catch (OperationCanceledException)
                    {
                        result.TrySetCanceled();
                    }
                    catch (Exception exception)
                    {
                        result.TrySetException(exception);
                    }
                }
                if (IsMainThread)
                {
                    Run();
                }
                else
                {
                    _context.Post(_ => Run(), null);
                }
                return result.Task;
            }
        }

        private async Task VerifyCandidatesAsync()
        {
            const string leftSnapshot = "snapshot=left-1;parent=none;syntheticProgress=10";
            const string rightSnapshot = "snapshot=right-1;parent=none;syntheticProgress=20";
            const string updatedLeft = "snapshot=left-2;parent=left-1;syntheticProgress=11";
            Dictionary<string, Item> initial = await LoadKeysAsync();
            Assert.That(initial.Count, Is.Zero, "Refusing preexisting candidate keys; no automatic reset.");

            // Two independent first writers, one fixed authenticated subject, no shared destination key.
            // Discard successful response values deliberately; this is not injected network packet loss.
            Task<Dictionary<string, string>> left = SaveValueAsync(CandidateLeftKey, leftSnapshot, null);
            Task<Dictionary<string, string>> right = SaveValueAsync(CandidateRightKey, rightSnapshot, null);
            await Task.WhenAll(left, right);

            EnsureActive();
            List<ItemKey> keys = await CloudSaveService.Instance.Data.Player.ListAllKeysAsync(
                new Unity.Services.CloudSave.Models.Data.Player.ListAllKeysOptions());
            bool hasLeft = false;
            bool hasRight = false;
            foreach (ItemKey key in keys)
            {
                hasLeft |= key.Key == CandidateLeftKey;
                hasRight |= key.Key == CandidateRightKey;
            }
            Assert.That(hasLeft && hasRight, Is.True, "Discovery must retain both competing candidates.");

            // Read only the allowlisted payloads. Reconcile identity/content without resending either creation.
            Dictionary<string, Item> loaded = await LoadKeysAsync();
            Assert.That(loaded.Count, Is.EqualTo(2));
            AssertValue(loaded, CandidateLeftKey, leftSnapshot);
            AssertValue(loaded, CandidateRightKey, rightSnapshot);
            string leftLock = loaded[CandidateLeftKey].WriteLock;
            string rightLock = loaded[CandidateRightKey].WriteLock;
            Dictionary<string, string> updated = await SaveValueAsync(CandidateLeftKey, updatedLeft, leftLock);
            Assert.That(updated[CandidateLeftKey], Is.Not.EqualTo(leftLock));
            bool staleAccepted = await TrySaveAsync(CandidateLeftKey, "must-not-be-stored", leftLock);
            Assert.That(staleAccepted, Is.False);

            loaded = await LoadKeysAsync();
            AssertValue(loaded, CandidateLeftKey, updatedLeft);
            AssertValue(loaded, CandidateRightKey, rightSnapshot);
            Assert.That(loaded[CandidateRightKey].WriteLock, Is.EqualTo(rightLock));
            Assert.That(loaded[CandidateLeftKey].WriteLock, Is.EqualTo(updated[CandidateLeftKey]));
            Debug.Log("[CloudSaveSandboxProbe] PASS: both candidates discovered and preserved; " +
                "read-back reconciled discarded responses; locked update isolated and stale update rejected.");
        }

        private async Task VerifyCloudAsync()
        {
            Dictionary<string, Item> initial = await LoadKeysAsync();
            Assert.That(initial.Count, Is.Zero, "Refusing preexisting test keys; inspect before any rerun.");

            Dictionary<string, string> created = await SaveValueAsync(CasKey, "cas-initial", null);
            Assert.That(string.IsNullOrEmpty(created[CasKey]), Is.False);
            Dictionary<string, Item> loaded = await LoadKeysAsync();
            AssertValue(loaded, CasKey, "cas-initial");
            string originalLock = loaded[CasKey].WriteLock;

            Dictionary<string, string> updated = await SaveValueAsync(CasKey, "cas-updated", originalLock);
            string currentLock = updated[CasKey];
            Assert.That(currentLock, Is.Not.EqualTo(originalLock));
            bool staleAccepted = await TrySaveAsync(CasKey, "must-not-be-stored", originalLock);
            Assert.That(staleAccepted, Is.False, "A stale revision must be rejected as a write conflict.");
            loaded = await LoadKeysAsync();
            AssertValue(loaded, CasKey, "cas-updated");
            Assert.That(loaded[CasKey].WriteLock, Is.EqualTo(currentLock));

            // Start both requests before awaiting; the auth session stays fixed until both finish.
            Task<bool> left = TrySaveAsync(CasKey, "cas-left", currentLock);
            Task<bool> right = TrySaveAsync(CasKey, "cas-right", currentLock);
            bool[] accepted = await Task.WhenAll(left, right);
            Assert.That((accepted[0] ? 1 : 0) + (accepted[1] ? 1 : 0), Is.EqualTo(1),
                "Only one writer may commit against a shared revision.");
            loaded = await LoadKeysAsync();
            AssertValue(loaded, CasKey, accepted[0] ? "cas-left" : "cas-right");
            Debug.Log("[CloudSaveSandboxProbe] PASS: read/write, stale rejection and concurrent revision check.");

            // Two writers previously observed this key absent. No lock is NOT create-if-absent.
            await SaveValueAsync(CreateKey, "first-creator", null);
            await SaveValueAsync(CreateKey, "second-unlocked-writer", null);
            loaded = await LoadKeysAsync();
            AssertValue(loaded, CreateKey, "second-unlocked-writer");
            Debug.Log("[CloudSaveSandboxProbe] CONFIRMED: omitted writeLock overwrites an existing key; " +
                "it cannot enforce create-if-absent.");

            EnsureActive();
            _authentication.SignOut();
            _authentication.SwitchProfile(ProfileB);
            Assert.That(_authentication.SessionTokenExists, Is.True, "Restore B only; no account creation.");
            await _authentication.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false });
            EnsureActive();
            Assert.That(_authentication.PlayerId == _playerA, Is.False, "A and B must be distinct subjects.");
            Dictionary<string, Item> other = await LoadKeysAsync();
            Assert.That(other.Count, Is.Zero, "B must not see A's two test keys.");

            EnsureActive();
            _authentication.SignOut();
            _authentication.SwitchProfile(ProfileA);
            await _authentication.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false });
            EnsureActive();
            Assert.That(_authentication.PlayerId == _playerA, Is.True, "Restored the wrong A subject.");
            Dictionary<string, Item> restored = await LoadKeysAsync();
            AssertValue(restored, CasKey, accepted[0] ? "cas-left" : "cas-right");
            AssertValue(restored, CreateKey, "second-unlocked-writer");
            Debug.Log("[CloudSaveSandboxProbe] PASS: A/B key isolation and A read-back after auth restore.");
        }

        private Task<Dictionary<string, Item>> LoadKeysAsync()
        {
            EnsureActive();
            return CloudSaveService.Instance.Data.Player.LoadAsync(
                _isCandidateProbe
                    ? new HashSet<string> { CandidateLeftKey, CandidateRightKey }
                    : new HashSet<string> { CasKey, CreateKey },
                new Unity.Services.CloudSave.Models.Data.Player.LoadOptions());
        }

        private Task<Dictionary<string, string>> SaveValueAsync(string key, string value, string writeLock)
        {
            EnsureActive();
            Assert.That(_authentication.Profile, Is.EqualTo(ProfileA));
            Assert.That(_authentication.PlayerId == _playerA, Is.True, "Refusing a changed authentication subject.");
            bool isAllowed = _isCandidateProbe
                ? key == CandidateLeftKey || key == CandidateRightKey
                : key == CasKey || key == CreateKey;
            Assert.That(isAllowed, Is.True, "Refusing a key outside the selected probe.");
            return CloudSaveService.Instance.Data.Player.SaveAsync(
                new Dictionary<string, SaveItem> { { key, new SaveItem(value, writeLock) } },
                new Unity.Services.CloudSave.Models.Data.Player.SaveOptions());
        }

        private async Task<bool> TrySaveAsync(string key, string value, string writeLock)
        {
            try
            {
                await SaveValueAsync(key, value, writeLock);
                return true;
            }
            catch (CloudSaveConflictException)
            {
                return false;
            }
        }

        private void EnsureActive()
        {
            if (_stopRequested)
            {
                throw new OperationCanceledException("Probe stopped; do not start another SDK request.");
            }
            Assert.That(_authentication.IsAuthorized, Is.True);
            Assert.That(_authentication.Profile == ProfileA || _authentication.Profile == ProfileB, Is.True);
        }

        private static void AssertValue(Dictionary<string, Item> items, string key, string expected)
        {
            Assert.That(items.ContainsKey(key), Is.True);
            Assert.That(items[key].Value.GetAs<string>(), Is.EqualTo(expected));
            Assert.That(string.IsNullOrEmpty(items[key].WriteLock), Is.False);
        }

        private IEnumerator AwaitOperation(Task operation, string stage)
        {
            _pending = operation;
            double deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            while (!operation.IsCompleted && EditorApplication.timeSinceStartup < deadline)
            {
                yield return null;
            }
            if (!operation.IsCompleted)
            {
                _stopRequested = true;
            }
            Assert.That(operation.IsCompleted, Is.True,
                stage + " timed out; outcome is unknown. Do not repeat creation or change SDK identity.");
            if (operation.IsFaulted)
            {
                Exception exception = operation.Exception.GetBaseException();
                if (exception is AssertionException)
                {
                    _pending = null;
                    throw exception;
                }
                _pending = null;
                // Never forward provider response bodies, cached credentials or bearer tokens into test output.
                string code = exception is RequestFailedException request
                    ? request.ErrorCode.ToString() : "unavailable";
                Assert.Fail(stage + " failed: " + exception.GetType().Name + "; code=" + code);
            }
            Assert.That(operation.IsCanceled, Is.False, stage + " cancelled.");
            _pending = null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_setupRefused || !SessionState.GetBool(OwnershipKey, false))
            {
                yield break;
            }
            bool unresolved = false;
            if (Application.isPlaying)
            {
                if (_pending != null)
                {
                    double deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
                    while (!_pending.IsCompleted && EditorApplication.timeSinceStartup < deadline)
                    {
                        yield return null;
                    }
                    unresolved = !_pending.IsCompleted;
                    if (_pending.IsFaulted)
                    {
                        _ = _pending.Exception;
                    }
                }
                // Caller timeout does not authorize changing credentials while an SDK request is unresolved.
                if (!unresolved && _authentication != null)
                {
                    _authentication.SignOut();
                    _authentication.SwitchProfile(ProfileA);
                }
                yield return new ExitPlayMode();
            }
            string path = SessionState.GetString(StartSceneKey, "");
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            UnityRuntimeDebugHostPlayModeTests.AssertRunnerScene();
            SessionState.EraseString(StartSceneKey);
            SessionState.EraseBool(OwnershipKey);
            Assert.That(unresolved, Is.False,
                "SDK operation remained unresolved at Play Mode exit; no automatic retry is safe.");
        }
    }
}
