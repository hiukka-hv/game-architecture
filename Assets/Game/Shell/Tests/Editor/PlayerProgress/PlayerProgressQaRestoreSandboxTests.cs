using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Debugging;
using Game.Persistent;
using Game.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.PlayerProgress.Tests
{
    // Opt-in acceptance against the configured project and existing caller. Never uploads progress.
    public sealed class PlayerProgressQaRestoreSandboxTests
    {
        private const string ConfigurationPath = "UserSettings/PlayerProgressQaRestore.json";
        private const string StartSceneKey = "UnityArchitect.Tests.QaRestore.StartScene";
        private const string OwnershipKey = "UnityArchitect.Tests.QaRestore.Active";
        private const double TimeoutSeconds = 120;
        private UnityApplicationBootstrap _bootstrap;
        private GamePlayerProgressQaSessionService _qa;
        private IApplicationRouteRestart _restart;
        private Task _pending;

        [UnityTest]
        [Category("LiveSandbox")]
        [Explicit("Authorized live QA lookup and local copy only. Requires an opt-in configuration and backup.")]
        public IEnumerator Lookup_WhenExistingPlayerAuthorized_RestoresAllSectionsThroughInitAndReturns()
        {
            Assert.That(File.Exists(ConfigurationPath), Is.True, "Missing local opt-in configuration.");
            Configuration config = JsonUtility.FromJson<Configuration>(File.ReadAllText(ConfigurationPath));
            Assert.That(config.Authorized, Is.True);
            Assert.That(Application.cloudProjectId, Is.EqualTo(config.ProjectId));
            Assert.That(File.Exists(config.BaselinePath), Is.True);
            Assert.That(Directory.Exists(config.BackupPath), Is.True);
            Assert.That(SessionState.GetBool(OwnershipKey, false), Is.False);
            SceneAsset startup = AssetDatabase.LoadAssetAtPath<SceneAsset>(config.BootstrapPath);
            Assert.That(startup, Is.Not.Null);
            SessionState.SetString(StartSceneKey, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetBool(OwnershipKey, true);
            EditorSceneManager.playModeStartScene = startup;

            yield return new EnterPlayMode();
            // Re-read after domain reload; do not retain credentials or scene objects across reloads.
            config = JsonUtility.FromJson<Configuration>(File.ReadAllText(ConfigurationPath));
            _bootstrap = UnityEngine.Object.FindFirstObjectByType<UnityApplicationBootstrap>();
            Assert.That(_bootstrap, Is.Not.Null, "The configured startup scene must own Bootstrap.");
            yield return Await(_bootstrap.WaitForStartupAsync().AsTask(), "startup");
            var services = _bootstrap.Application.Services;
            ISharedServiceProvider shared = services.GetRequiredService<ISharedServiceProvider>();
            PlayerCloudRuntime runtime = shared.GetRequiredService<PlayerCloudRuntime>();
            Assert.That(runtime.CurrentSession, Is.Not.Null, "Restore the existing QA caller before this probe.");
            Assert.That(runtime.CurrentSession.SubjectId, Is.EqualTo(config.CallerPlayerId));
            Assert.That(runtime.CurrentSession.EnvironmentId, Is.EqualTo(config.EnvironmentId));
            GamePlayerProgressService progress = shared.GetRequiredService<GamePlayerProgressService>();
            GamePlayerCloudProgressService cloud = shared.GetRequiredService<GamePlayerCloudProgressService>();
            Assert.That(cloud.Capture().CanSave, Is.False, "The cleared local profile must await a cloud decision.");
            _qa = shared.GetRequiredService<GamePlayerProgressQaSessionService>();
            _restart = services.GetRequiredService<IApplicationRouteRestart>();
            IApplicationRouteNavigator routes = services.GetRequiredService<IApplicationRouteNavigator>();
            PlayerProgressSnapshot previous = progress.Session.DurableCheckpoint.Snapshot;
            string previousProfile = progress.Session.Profile.StorageKey;
            string previousSettings = JsonUtility.ToJson(shared.GetRequiredService<GameSettings>().CreateData());
            DebugPage page = new PlayerProgressDebugPageProvider(
                new DebugServiceAccessor(services, shared)).CreatePage();
            DebugTextField input = Control<DebugTextField>(page, "Player ID");
            Assert.That(input.VisibleWhen(), Is.True);
            input.SetValue(config.SourcePlayerId);
            DebugButton fetch = Control<DebugButton>(page, "Fetch player data");
            Assert.That(fetch.VisibleWhen(), Is.True);
            yield return Await(fetch.ExecuteAsync(), "live lookup");
            GamePlayerProgressQaLookupService lookup = shared.GetRequiredService<GamePlayerProgressQaLookupService>();
            Assert.That(lookup.Result, Is.Not.Null, lookup.Message);
            Assert.That(lookup.Result.Status, Is.EqualTo(PlayerProgressCloudReadStatus.ObservedCandidates));
            Assert.That(lookup.Result.Profile.SubjectId, Is.EqualTo(config.SourcePlayerId));
            Baseline baseline = JsonUtility.FromJson<Baseline>(File.ReadAllText(config.BaselinePath));
            string snapshotId = baseline.SnapshotId;
            int index = -1;
            for (int candidateIndex = 0; candidateIndex < lookup.Result.Candidates.Count; candidateIndex++)
            {
                if (lookup.Result.Candidates[candidateIndex].Snapshot.Id == snapshotId)
                {
                    index = candidateIndex;
                }
            }
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "Expected cloud snapshot is missing.");
            PlayerProgressSnapshot expected = lookup.Result.Candidates[index].Snapshot;
            AssertBaseline(expected, baseline);
            Control<DebugChoice>(page, "Player snapshot").Select(index + 1);
            DebugButton apply = Control<DebugButton>(page, "Use player copy");
            Assert.That(apply.VisibleWhen(), Is.True);
            int oldSceneHandle = SceneManager.GetActiveScene().handle;
            yield return Await(apply.ExecuteAsync(), "QA copy and Init restart");
            Assert.That(_qa.IsActive, Is.True);
            Assert.That(_qa.HasPendingReload, Is.False);
            Assert.That(progress.Session.Profile.Kind, Is.EqualTo(PlayerProgressProfileKind.QaCopy));
            Assert.That(progress.Session.Profile.StorageKey, Is.Not.EqualTo(lookup.Result.Profile.StorageKey));
            AssertSections(progress.Session.DurableCheckpoint.Snapshot, expected);
            Assert.That(routes.CurrentRoute,
                Is.SameAs(services.GetRequiredService<ApplicationRoutingConfig>().InitialRoute));
            Assert.That(SceneManager.GetActiveScene().handle, Is.Not.EqualTo(oldSceneHandle));
            Assert.That(progress.CanEditData, Is.True);
            Assert.That(cloud.Capture().CanSave, Is.False, "QA copy cannot upload into the caller or source account.");
            GameSettingsData restored = progress.Session.Read(GameSettingsProgressDefinition.Definition).Value;
            Assert.That(JsonUtility.ToJson(shared.GetRequiredService<GameSettings>().CreateData()),
                Is.EqualTo(JsonUtility.ToJson(restored)), "Live settings must reflect the imported section.");
            Debug.Log("[QaRestoreAcceptance] Imported all " + expected.Sections.Count +
                " sections; live settings synchronized; scene rebuilt through Init; cloud save unavailable.");
            yield return Await(Control<DebugButton>(page, "Exit player copy").ExecuteAsync(), "exit QA through Init");
            Assert.That(_qa.IsActive, Is.False);
            Assert.That(progress.Session.Profile.StorageKey, Is.EqualTo(previousProfile));
            AssertSections(progress.Session.DurableCheckpoint.Snapshot, previous);
            Assert.That(JsonUtility.ToJson(shared.GetRequiredService<GameSettings>().CreateData()),
                Is.EqualTo(previousSettings));
            Debug.Log("[QaRestoreAcceptance] PASS: actual provider lookup, full local copy, " +
                "Init restart, settings and QA exit.");
        }

        private static T Control<T>(DebugPage page, string label) where T : DebugControl
        {
            T control = page.Controls.FirstOrDefault(value => value.Label == label) as T;
            Assert.That(control, Is.Not.Null, label);
            return control;
        }

        private static void AssertBaseline(PlayerProgressSnapshot snapshot, Baseline baseline)
        {
            Section[] sections = baseline.Sections;
            Assert.That(snapshot.Sections.Count, Is.EqualTo(sections.Length));
            foreach (PlayerProgressSection section in snapshot.Sections)
            {
                Section expected = sections.Single(value => value.Id == section.Id);
                Assert.That(section.SchemaVersion, Is.EqualTo(expected.SchemaVersion));
                Assert.That(section.CopyPayload(), Is.EqualTo(Convert.FromBase64String(expected.PayloadBase64)));
            }
        }

        private static void AssertSections(PlayerProgressSnapshot actual, PlayerProgressSnapshot expected)
        {
            Assert.That(actual.Sections.Count, Is.EqualTo(expected.Sections.Count));
            foreach (PlayerProgressSection section in expected.Sections)
            {
                PlayerProgressSection restored = actual.Sections.Single(value => value.Id == section.Id);
                Assert.That(restored.SchemaVersion, Is.EqualTo(section.SchemaVersion));
                Assert.That(restored.CopyPayload(), Is.EqualTo(section.CopyPayload()), section.Id);
            }
        }

        private IEnumerator Await(Task operation, string stage)
        {
            _pending = operation;
            double deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            while (!operation.IsCompleted && EditorApplication.timeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(operation.IsCompleted, Is.True, stage + " timed out; inspect before retrying.");
            Assert.That(operation.IsCanceled, Is.False, stage + " canceled.");
            if (operation.IsFaulted)
            {
                string type = operation.Exception.GetBaseException().GetType().Name;
                _pending = null;
                Assert.Fail(stage + " failed: " + type);
            }
            _pending = null;
        }

        [Serializable]
        private sealed class Configuration
        {
            public bool Authorized = false;
            public string ProjectId = string.Empty;
            public string BaselinePath = string.Empty;
            public string BackupPath = string.Empty;
            public string BootstrapPath = string.Empty;
            public string CallerPlayerId = string.Empty;
            public string EnvironmentId = string.Empty;
            public string SourcePlayerId = string.Empty;
        }

        [Serializable]
        private sealed class Baseline
        {
            public string SnapshotId = string.Empty;
            public Section[] Sections = Array.Empty<Section>();
        }

        [Serializable]
        private sealed class Section
        {
            public string Id = string.Empty;
            public int SchemaVersion = 0;
            public string PayloadBase64 = string.Empty;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (!SessionState.GetBool(OwnershipKey, false))
            {
                yield break;
            }
            if (Application.isPlaying)
            {
                if (_pending != null && !_pending.IsCompleted)
                {
                    yield return Await(_pending, "drain before cleanup");
                }
                if (_qa != null && _qa.IsActive && !_qa.HasPendingReload)
                {
                    yield return Await(_qa.ExitAsync(_restart), "restore previous profile during cleanup");
                }
                if (_bootstrap != null && _bootstrap.Application != null)
                {
                    yield return Await(_bootstrap.ShutdownAsync().AsTask(), "application shutdown");
                }
                yield return new ExitPlayMode();
            }
            string previous = SessionState.GetString(StartSceneKey, string.Empty);
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
            SessionState.EraseString(StartSceneKey);
            SessionState.EraseBool(OwnershipKey);
        }
    }
}
