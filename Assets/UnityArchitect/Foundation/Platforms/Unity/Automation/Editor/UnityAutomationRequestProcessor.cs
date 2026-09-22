using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    [InitializeOnLoad]
    internal static class UnityAutomationRequestProcessor
    {
        private const double PollIntervalSeconds = 0.25d;
        private const double ImportSettleSeconds = 0.75d;
        private const double AssetDatabaseQuietPeriodSeconds = 2d;

        private static readonly UnityAutomationFileStore Store = new();
        private static readonly UnityAutomationAssetDatabaseSettler
            AssetDatabaseSettler = new(
                TimeSpan.FromSeconds(AssetDatabaseQuietPeriodSeconds));

        private static double _nextPollTime;
        private static UnityAutomationTestRunCallback _testCallback;

        static UnityAutomationRequestProcessor()
        {
            CompilationPipeline.compilationStarted -=
                OnCompilationStarted;
            CompilationPipeline.compilationStarted +=
                OnCompilationStarted;
            CompilationPipeline.assemblyCompilationFinished -=
                OnAssemblyCompilationFinished;
            CompilationPipeline.assemblyCompilationFinished +=
                OnAssemblyCompilationFinished;
            CompilationPipeline.compilationFinished -=
                OnCompilationFinished;
            CompilationPipeline.compilationFinished +=
                OnCompilationFinished;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            RestoreTestCallback();
        }

        private static void OnBeforeAssemblyReload()
        {
            _testCallback?.Dispose();
            _testCallback = null;
        }

        private static void RestoreTestCallback()
        {
            if (_testCallback != null ||
                !Store.TryReadActive(out UnityAutomationProtocol.ActiveState active, out _) ||
                active.Request == null ||
                active.Stage != UnityAutomationProtocol.TestingStage ||
                active.Request.TestRunner != UnityAutomationProtocol.UnityTestRunner ||
                string.IsNullOrEmpty(active.TestRunId))
            {
                return;
            }

            TestRunnerApi api = ScriptableObject.CreateInstance<TestRunnerApi>();
            _testCallback = new UnityAutomationTestRunCallback(
                api, Store, active.Request.Token, GetDiscoveredAssemblies(), OnTestRunCompleted);
            _testCallback.AttachRunId(active.TestRunId);
            api.RegisterCallbacks(_testCallback);
            Debug.Log($"Unity automation restored callback for {active.Request.Token}.");
        }

        private static void Poll()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < _nextPollTime)
            {
                return;
            }

            _nextPollTime = now + PollIntervalSeconds;

            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            try
            {
                if (Store.HasActive)
                {
                    ResumeActiveRequest();
                }
                else if (Store.HasRequest)
                {
                    StartRequest();
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void StartRequest()
        {
            if (!Store.TryReadRequest(
                    out UnityAutomationProtocol.Request request,
                    out string readReason))
            {
                Debug.LogError(readReason);
                DeleteFileIfExists(Store.RequestPath);
                return;
            }

            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.ActiveState active =
                new UnityAutomationProtocol.ActiveState(
                    request,
                    UnityAutomationProtocol.UtcTimestamp(utcNow));
            Store.WriteActive(active);
            Store.DeleteRequestIfToken(request.Token);
            Store.DeleteResult();

            if (!UnityAutomationProtocol.TryValidateRequest(
                    request,
                    utcNow,
                    out string validationReason))
            {
                Complete(
                    active,
                    UnityAutomationProtocol.RejectedStatus,
                    validationReason,
                    Array.Empty<string>());
                return;
            }

            active.MarkAwaitingCompilation(
                UnityAutomationProtocol.UtcTimestamp(
                    DateTime.UtcNow.AddSeconds(ImportSettleSeconds)));
            Store.WriteActive(active);

            try
            {
                foreach (string path in
                         UnityAutomationImportPlan.GetSourcePaths(request))
                {
                    AssetDatabase.ImportAsset(
                        path,
                        UnityAutomationImportPlan.SourceImportOptions);
                }

                AssetDatabase.Refresh(
                    UnityAutomationImportPlan.RefreshOptions);
            }
            catch (Exception exception)
            {
                Complete(
                    active,
                    UnityAutomationProtocol.FailedStatus,
                    "Unity asset import or refresh failed: " +
                    exception.Message,
                    Array.Empty<string>());
            }
        }

        private static void ResumeActiveRequest()
        {
            if (!Store.TryReadActive(
                    out UnityAutomationProtocol.ActiveState active,
                    out string reason))
            {
                Debug.LogError(reason);
                DeleteFileIfExists(Store.ActivePath);
                return;
            }

            if (active.Request == null)
            {
                Debug.LogError(
                    "The active Unity automation request has no request data.");
                DeleteFileIfExists(Store.ActivePath);
                return;
            }

            if (UnityAutomationProtocol.IsExpired(
                    active.Request,
                    DateTime.UtcNow))
            {
                if (!string.IsNullOrEmpty(active.TestRunId))
                {
                    TestRunnerApi.CancelTestRun(active.TestRunId);
                }

                _testCallback?.Dispose();
                _testCallback = null;
                Complete(
                    active,
                    UnityAutomationProtocol.FailedStatus,
                    "The Unity automation request timed out.",
                    GetDiscoveredAssemblies());
                return;
            }

            switch (active.Stage)
            {
                case UnityAutomationProtocol.ImportingStage:
                    active.MarkAwaitingCompilation(
                        UnityAutomationProtocol.UtcTimestamp(
                            DateTime.UtcNow.AddSeconds(
                                ImportSettleSeconds)));
                    Store.WriteActive(active);
                    break;

                case UnityAutomationProtocol.AwaitingCompilationStage:
                    if (HasSettled(active))
                    {
                        FinalizeCompilation(active);
                    }

                    break;

                case UnityAutomationProtocol.CompilingStage:
                case UnityAutomationProtocol.AwaitingReloadStage:
                    ReturnToAssetDatabaseSettleGate(active);
                    break;

                case UnityAutomationProtocol.TestingStage:
                    RestoreTestCallback();
                    break;

                default:
                    Complete(
                        active,
                        UnityAutomationProtocol.FailedStatus,
                        $"Unknown automation stage '{active.Stage}'.",
                        GetDiscoveredAssemblies());
                    break;
            }
        }

        private static bool HasSettled(
            UnityAutomationProtocol.ActiveState active)
        {
            if (!DateTime.TryParse(
                    active.SettleAfterUtc,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal |
                    DateTimeStyles.AdjustToUniversal,
                    out DateTime settleAfterUtc))
            {
                return false;
            }

            return AssetDatabaseSettler.IsSettled(
                active.Request.Token,
                DateTime.UtcNow,
                settleAfterUtc,
                AssetDatabase.GlobalArtifactDependencyVersion,
                AssetDatabase.GlobalArtifactProcessedVersion);
        }

        private static void ReturnToAssetDatabaseSettleGate(
            UnityAutomationProtocol.ActiveState active)
        {
            active.MarkAwaitingCompilation(
                UnityAutomationProtocol.UtcTimestamp(
                    DateTime.UtcNow.AddSeconds(ImportSettleSeconds)));
            Store.WriteActive(active);
        }

        private static void FinalizeCompilation(
            UnityAutomationProtocol.ActiveState active)
        {
            if (!UnityAutomationSourceSnapshot.TryVerifyCurrent(
                    active.Request,
                    out string sourceReason))
            {
                Complete(
                    active,
                    UnityAutomationProtocol.RejectedStatus,
                    sourceReason,
                    GetDiscoveredAssemblies());
                return;
            }

            string[] discoveredAssemblies = GetDiscoveredAssemblies();
            string[] missingAssemblies = active.Request.RequiredAssemblies
                .Except(discoveredAssemblies, StringComparer.Ordinal)
                .ToArray();
            if (missingAssemblies.Length > 0)
            {
                Complete(
                    active,
                    UnityAutomationProtocol.FailedStatus,
                    "Required Unity assemblies were not discovered: " +
                    string.Join(", ", missingAssemblies),
                    discoveredAssemblies);
                return;
            }

            bool hasCompilerErrors =
                EditorUtility.scriptCompilationFailed ||
                active.CompilerDiagnostics.Any(
                    value => value.Severity == "Error");
            if (hasCompilerErrors)
            {
                Complete(
                    active,
                    UnityAutomationProtocol.FailedStatus,
                    "Unity script compilation failed.",
                    discoveredAssemblies);
                return;
            }

            if (active.Request.Operation ==
                UnityAutomationProtocol.CompileOperation)
            {
                Complete(
                    active,
                    UnityAutomationProtocol.PassedStatus,
                    "Unity imported the requested source and compilation passed.",
                    discoveredAssemblies);
                return;
            }

            if (active.Request.TestRunner ==
                UnityAutomationProtocol.NUnitContractRunner)
            {
                RunNUnitContractTests(active, discoveredAssemblies);
                return;
            }

            StartTests(active, discoveredAssemblies);
        }

        private static void RunNUnitContractTests(
            UnityAutomationProtocol.ActiveState active,
            string[] discoveredAssemblies)
        {
            active.MarkTesting(null);
            Store.WriteActive(active);

            UnityAutomationNUnitContractRunner.RunResult run =
                UnityAutomationNUnitContractRunner.Execute(
                    active.Request,
                    Store.GetTestResultPath(active.Request.Token));
            active.SetDiscoveredTestCount(run.Discovered);
            foreach (UnityAutomationProtocol.TestFailure failure in
                     run.Failures)
            {
                active.AddTestFailure(failure);
            }

            Store.WriteActive(active);
            UnityAutomationProtocol.Result terminal =
                new UnityAutomationProtocol.Result(
                    active,
                    run.Succeeded
                        ? UnityAutomationProtocol.PassedStatus
                        : UnityAutomationProtocol.FailedStatus,
                    run.Reason,
                    UnityAutomationProtocol.UtcTimestamp(DateTime.UtcNow),
                    discoveredAssemblies);
            terminal.SetTestSummary(
                run.Total,
                run.Passed,
                run.Failed,
                run.Skipped,
                run.Inconclusive,
                run.Duration,
                run.XmlPath);
            Store.WriteResult(terminal);
            Store.DeleteActiveIfToken(active.Request.Token);
            Store.DeleteRequestIfToken(active.Request.Token);

            Debug.Log(
                run.Succeeded
                    ? $"Unity automation NUnit contract tests passed for " +
                      $"token {active.Request.Token}: " +
                      $"{run.Passed}/{run.Total}."
                    : $"Unity automation NUnit contract tests failed for " +
                      $"token {active.Request.Token}: {run.Reason}");
        }

        private static void StartTests(
            UnityAutomationProtocol.ActiveState active,
            string[] discoveredAssemblies)
        {
            TestRunnerApi api =
                ScriptableObject.CreateInstance<TestRunnerApi>();
            _testCallback = new UnityAutomationTestRunCallback(
                api,
                Store,
                active.Request.Token,
                discoveredAssemblies,
                OnTestRunCompleted);
            api.RegisterCallbacks(_testCallback);

            Filter filter = new Filter
            {
                testMode = UnityEditor.TestTools.TestRunner.Api.TestMode.EditMode,
                assemblyNames = active.Request.RequiredAssemblies,
                testNames = active.Request.TestNames
            };
            ExecutionSettings settings =
                new ExecutionSettings(filter);

            active.MarkTesting(null);
            Store.WriteActive(active);

            try
            {
                string runId = api.Execute(settings);
                _testCallback.AttachRunId(runId);

                if (Store.TryReadActive(
                        out UnityAutomationProtocol.ActiveState current,
                        out _) &&
                    current.Request.Token == active.Request.Token &&
                    current.Stage == UnityAutomationProtocol.TestingStage)
                {
                    current.MarkTesting(runId);
                    Store.WriteActive(current);
                }
            }
            catch (Exception exception)
            {
                _testCallback.Dispose();
                _testCallback = null;
                Complete(
                    active,
                    UnityAutomationProtocol.FailedStatus,
                    "Unity Test Runner could not start: " +
                    exception.Message,
                    discoveredAssemblies);
            }
        }

        private static void OnCompilationStarted(object context)
        {
            if (!Store.TryReadActive(
                    out UnityAutomationProtocol.ActiveState active,
                    out _) ||
                active.Request == null ||
                (active.Stage != UnityAutomationProtocol.ImportingStage &&
                 active.Stage !=
                 UnityAutomationProtocol.AwaitingCompilationStage))
            {
                return;
            }

            active.MarkCompilationStarted();
            Store.WriteActive(active);
        }

        private static void OnAssemblyCompilationFinished(
            string assemblyPath,
            CompilerMessage[] messages)
        {
            if (!Store.TryReadActive(
                    out UnityAutomationProtocol.ActiveState active,
                    out _) ||
                active.Request == null ||
                active.Stage != UnityAutomationProtocol.CompilingStage)
            {
                return;
            }

            string assembly =
                Path.GetFileNameWithoutExtension(assemblyPath);
            active.AddDiagnostics(
                messages.Select(
                    message =>
                        new UnityAutomationProtocol.CompilerDiagnostic(
                            assembly,
                            message.type.ToString(),
                            NormalizeDiagnosticPath(message.file),
                            message.line,
                            message.column,
                            message.message)));
            Store.WriteActive(active);
        }

        private static void OnCompilationFinished(object context)
        {
            if (!Store.TryReadActive(
                    out UnityAutomationProtocol.ActiveState active,
                    out _) ||
                active.Request == null ||
                active.Stage != UnityAutomationProtocol.CompilingStage)
            {
                return;
            }

            active.MarkAwaitingReload();
            Store.WriteActive(active);
        }

        private static string NormalizeDiagnosticPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return string.Empty;
            }

            return path.Replace('\\', '/');
        }

        private static string[] GetDiscoveredAssemblies()
        {
            return CompilationPipeline.GetAssemblies()
                .Select(assembly => assembly.name)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
        }

        private static void Complete(
            UnityAutomationProtocol.ActiveState active,
            string status,
            string reason,
            string[] discoveredAssemblies)
        {
            UnityAutomationProtocol.Result result =
                new UnityAutomationProtocol.Result(
                    active,
                    status,
                    reason,
                    UnityAutomationProtocol.UtcTimestamp(DateTime.UtcNow),
                    discoveredAssemblies);
            Store.WriteResult(result);
            Store.DeleteActiveIfToken(active.Request.Token);
            Store.DeleteRequestIfToken(active.Request.Token);

            if (status == UnityAutomationProtocol.PassedStatus)
            {
                Debug.Log(
                    $"Unity automation {active.Request.Operation} passed " +
                    $"for token {active.Request.Token}.");
            }
            else
            {
                Debug.Log(
                    $"Unity automation {active.Request.Operation} ended with " +
                    $"{status}: {reason}");
            }
        }

        private static void OnTestRunCompleted()
        {
            _testCallback = null;
        }

        private static void DeleteFileIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
