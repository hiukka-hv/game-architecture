using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Debugging.Tests;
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
