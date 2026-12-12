using System;
using System.Collections;
using System.Threading.Tasks;
using Game.Debugging.Tests;
using NUnit.Framework;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using Unity.Services.Core.Editor.Environments;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Identity.Tests
{
    // External integration probe only; never a default suite or a gameplay authentication implementation.
    public sealed class UnityAuthenticationSandboxTests
    {
        private const string ProjectId = "3abd7f24-235b-4bfa-a18f-135a09c76b52";
        private const string EnvironmentName = "sandbox";
        private const string ProfileA = "playerprogress-p1-a";
        private const string ProfileB = "playerprogress-p1-b";
        private const string StartSceneKey = "UnityArchitect.Tests.IdentitySandbox.StartScene";
        private const string OwnershipKey = "UnityArchitect.Tests.IdentitySandbox.Active";
        private const string AttemptPrefix = "UnityArchitect.Tests.IdentitySandbox.CreateAttempt.";
        private const double TimeoutSeconds = 120;
        private Task _pending;
        private IAuthenticationService _authentication;
        private bool _setupRefused;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _setupRefused = true;
            Assert.That(Application.isPlaying, Is.False);
            Assert.That(Application.cloudProjectId, Is.EqualTo(ProjectId), "Refusing a different UGS project.");
            UnityRuntimeDebugHostPlayModeTests.AssertRunnerScene();
            Assert.That(SessionState.GetBool(OwnershipKey, false), Is.False,
                "An earlier probe did not finish cleanup; inspect it before another run.");

            // Verify the server-side environment exists without changing the Dashboard/Editor selection.
            yield return AwaitOperation(EnvironmentsApi.Instance.RefreshAsync(), "List project environments");
            bool found = false;
            foreach (EnvironmentInfo environment in EnvironmentsApi.Instance.Environments)
            {
                found |= environment.Name == EnvironmentName;
            }
            Assert.That(found, Is.True, "The linked project must contain sandbox before any sign-in.");

            SessionState.SetString(StartSceneKey, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(OwnershipKey, true);
            _setupRefused = false;
            EditorSceneManager.playModeStartScene = null;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "IdentitySandboxProbe";
        }

        [UnityTest]
        [Category("LiveSandbox")]
        [Explicit("External UGS writes: authorized sandbox probe only; may create two test accounts.")]
        public IEnumerator Authentication_WhenSandboxAuthorized_RestoresAndSeparatesTestProfiles()
        {
            yield return new EnterPlayMode();
            Assert.That(Application.cloudProjectId, Is.EqualTo(ProjectId));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            Assert.That(SceneManager.GetActiveScene().GetRootGameObjects(), Is.Empty,
                "Do not initialize authentication alongside gameplay.");
            Assert.That(UnityServices.State, Is.EqualTo(ServicesInitializationState.Uninitialized),
                "Refusing an SDK instance whose environment/session was initialized elsewhere.");

            InitializationOptions options = new InitializationOptions()
                .SetEnvironmentName(EnvironmentName).SetProfile(ProfileA);
            yield return AwaitOperation(UnityServices.InitializeAsync(options), "Initialize sandbox");
            _authentication = AuthenticationService.Instance;
            Assert.That(_authentication.Profile, Is.EqualTo(ProfileA));
            Assert.That(_authentication.IsSignedIn, Is.False);
            yield return SignInTestProfile();
            string playerA = _authentication.PlayerId;
            Assert.That(string.IsNullOrEmpty(playerA), Is.False, "A must have an authenticated subject.");
            Assert.That(_authentication.IsAuthorized, Is.True);

            _authentication.SignOut();
            Assert.That(_authentication.IsSignedIn, Is.False);
            Assert.That(_authentication.SessionTokenExists, Is.True, "Logout must retain recoverable credentials.");
            yield return Restore();
            Assert.That(_authentication.PlayerId == playerA, Is.True, "Restore must recover A, not create a player.");

            _authentication.SignOut();
            _authentication.SwitchProfile(ProfileB);
            yield return SignInTestProfile();
            string playerB = _authentication.PlayerId;
            Assert.That(string.IsNullOrEmpty(playerB), Is.False);
            Assert.That(playerA != playerB, Is.True, "Dedicated A/B profiles must not share a subject.");

            _authentication.SignOut();
            _authentication.SwitchProfile(ProfileA);
            yield return Restore();
            Assert.That(_authentication.PlayerId == playerA, Is.True, "A/B/A restored the wrong subject.");

            _authentication.SignOut();
            _authentication.SwitchProfile(ProfileB);
            yield return Restore();
            Assert.That(_authentication.PlayerId == playerB, Is.True, "B restore returned the wrong subject.");
            Debug.Log("[IdentitySandboxProbe] PASS: sandbox initialization, A/B sign-in, logout and restore.");
        }

        private IEnumerator SignInTestProfile()
        {
            bool create = !_authentication.SessionTokenExists;
            string profile = _authentication.Profile;
            Assert.That(profile == ProfileA || profile == ProfileB, Is.True);
            if (create)
            {
                string marker = AttemptPrefix + ProjectId + "." + profile;
                Assert.That(EditorPrefs.GetBool(marker, false), Is.False,
                    "Account creation was already attempted for this slot; " +
                    "no automatic duplicate after lost response.");
                // Keep this non-secret intent marker even after success; credentials remain in the SDK's own store.
                EditorPrefs.SetBool(marker, true);
            }
            yield return AwaitOperation(
                _authentication.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = create }),
                create ? "Create test account" : "Restore existing test account");
        }

        private IEnumerator Restore()
        {
            Assert.That(_authentication.SessionTokenExists, Is.True);
            yield return AwaitOperation(
                _authentication.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = false }),
                "Restore without creation");
            Assert.That(_authentication.IsAuthorized, Is.True);
        }

        private IEnumerator AwaitOperation(Task operation, string stage)
        {
            _pending = operation;
            double deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            while (!operation.IsCompleted && EditorApplication.timeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(operation.IsCompleted, Is.True,
                stage + " timed out; outcome is unknown. Do not repeat creation or change SDK identity.");
            if (operation.IsFaulted)
            {
                Exception exception = operation.Exception.GetBaseException();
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
