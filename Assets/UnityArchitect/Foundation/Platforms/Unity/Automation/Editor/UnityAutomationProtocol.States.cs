using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static partial class UnityAutomationProtocol
    {
        [Serializable]
        internal sealed class ActiveState
        {
            [SerializeField]
            private Request request;
            [SerializeField]
            private string stage;
            [SerializeField]
            private string startedUtc;
            [SerializeField]
            private string settleAfterUtc;
            [SerializeField]
            private bool compilationStarted;
            [SerializeField]
            private CompilerDiagnostic[] compilerDiagnostics;
            [SerializeField]
            private string testRunId;
            [SerializeField]
            private int discoveredTestCount;
            [SerializeField]
            private bool hasTestDiscovery;
            [SerializeField]
            private string[] missingTestAssemblies;
            [SerializeField]
            private TestFailure[] testFailures;

            public ActiveState(Request request, string startedUtc)
            {
                this.request = request;
                stage = ImportingStage;
                this.startedUtc = startedUtc;
                settleAfterUtc = null;
                compilationStarted = false;
                compilerDiagnostics = Array.Empty<CompilerDiagnostic>();
                testRunId = null;
                discoveredTestCount = 0;
                testFailures = Array.Empty<TestFailure>();
            }

            public Request Request => request;
            public string Stage => stage;
            public string StartedUtc => startedUtc;
            public string SettleAfterUtc => settleAfterUtc;
            public bool CompilationStarted => compilationStarted;
            public CompilerDiagnostic[] CompilerDiagnostics =>
                compilerDiagnostics ?? Array.Empty<CompilerDiagnostic>();
            public string TestRunId => testRunId;
            public int DiscoveredTestCount => discoveredTestCount;
            public bool HasTestDiscovery => hasTestDiscovery;
            public string[] MissingTestAssemblies =>
                missingTestAssemblies ?? Array.Empty<string>();
            public TestFailure[] TestFailures =>
                testFailures ?? Array.Empty<TestFailure>();

            public void MarkAwaitingCompilation(string settleUtc)
            {
                stage = AwaitingCompilationStage;
                settleAfterUtc = settleUtc;
            }

            public void MarkCompilationStarted()
            {
                stage = CompilingStage;
                compilationStarted = true;
                compilerDiagnostics = Array.Empty<CompilerDiagnostic>();
            }

            public void AddDiagnostics(IEnumerable<CompilerDiagnostic> diagnostics)
            {
                compilerDiagnostics = CompilerDiagnostics
                    .Concat(diagnostics)
                    .ToArray();
            }

            public void MarkAwaitingReload()
            {
                stage = AwaitingReloadStage;
            }

            public void MarkTesting(string runId)
            {
                stage = TestingStage;
                testRunId = runId;
            }

            public void MarkPlaying()
            {
                stage = PlayingStage;
            }

            public void SetDiscoveredTestCount(int count)
            {
                discoveredTestCount = count;
            }

            public void SetTestDiscovery(int count, string[] missingAssemblies)
            {
                discoveredTestCount = count;
                missingTestAssemblies = missingAssemblies ?? Array.Empty<string>();
                hasTestDiscovery = true;
            }

            public void AddTestFailure(TestFailure failure)
            {
                testFailures = TestFailures
                    .Append(failure)
                    .Take(MaximumTestFailures)
                    .ToArray();
            }
        }

        [Serializable]
        internal sealed class Result
        {
            [SerializeField]
            private int schemaVersion;
            [SerializeField]
            private string token;
            [SerializeField]
            private string operation;
            [SerializeField]
            private string sourceHash;
            [SerializeField]
            private string status;
            [SerializeField]
            private string reason;
            [SerializeField]
            private string startedUtc;
            [SerializeField]
            private string completedUtc;
            [SerializeField]
            private string[] requiredAssemblies;
            [SerializeField]
            private string[] discoveredAssemblies;
            [SerializeField]
            private int compilerErrorCount;
            [SerializeField]
            private int compilerWarningCount;
            [SerializeField]
            private CompilerDiagnostic[] compilerDiagnostics;
            [SerializeField]
            private int testCount;
            [SerializeField]
            private int passedCount;
            [SerializeField]
            private int failedCount;
            [SerializeField]
            private int skippedCount;
            [SerializeField]
            private int inconclusiveCount;
            [SerializeField]
            private double durationSeconds;
            [SerializeField]
            private TestFailure[] testFailures;
            [SerializeField]
            private string nunitXmlPath;
            [SerializeField]
            private string commandName;
            [SerializeField]
            private string commandOutput;

            public Result(
                ActiveState active,
                string status,
                string reason,
                string completedUtc,
                string[] discoveredAssemblies)
            {
                schemaVersion = UnityAutomationProtocol.SchemaVersion;
                token = active.Request.Token;
                operation = active.Request.Operation;
                sourceHash = active.Request.SourceHash;
                this.status = status;
                this.reason = reason;
                startedUtc = active.StartedUtc;
                this.completedUtc = completedUtc;
                requiredAssemblies = active.Request.RequiredAssemblies;
                this.discoveredAssemblies = discoveredAssemblies;
                compilerDiagnostics = active.CompilerDiagnostics;
                compilerErrorCount = compilerDiagnostics.Count(value => value.Severity == "Error");
                compilerWarningCount = compilerDiagnostics.Count(value => value.Severity == "Warning");
                testFailures = active.TestFailures;
                commandName = active.Request.CommandName;
            }

            public int SchemaVersion => schemaVersion;
            public string Token => token;
            public string SourceHash => sourceHash;
            public string Status => status;
            public string CommandOutput => commandOutput;

            public void SetCommandOutput(string outputJson)
            {
                commandOutput = outputJson;
            }

            public void SetTestSummary(
                int total,
                int passed,
                int failed,
                int skipped,
                int inconclusive,
                double duration,
                string xmlPath)
            {
                testCount = total;
                passedCount = passed;
                failedCount = failed;
                skippedCount = skipped;
                inconclusiveCount = inconclusive;
                durationSeconds = duration;
                nunitXmlPath = xmlPath;
            }
        }
    }
}
