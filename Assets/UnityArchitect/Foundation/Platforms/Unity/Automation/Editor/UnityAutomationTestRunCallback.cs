using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal sealed class UnityAutomationTestRunCallback :
        ICallbacks,
        IDisposable
    {
        private readonly TestRunnerApi _api;
        private readonly UnityAutomationFileStore _store;
        private readonly string _token;
        private readonly string[] _compiledAssemblies;
        private readonly Action _completed;

        private bool _isDisposed;

        public UnityAutomationTestRunCallback(
            TestRunnerApi api,
            UnityAutomationFileStore store,
            string token,
            string[] compiledAssemblies,
            Action completed)
        {
            _api = api;
            _store = store;
            _token = token;
            _compiledAssemblies = compiledAssemblies;
            _completed = completed;
        }

        public void RunStarted(ITestAdaptor testsToRun)
        {
            if (!TryReadActive(out UnityAutomationProtocol.ActiveState active))
            {
                return;
            }

            string[] discoveredTestAssemblies =
                EnumerateTests(testsToRun)
                    .Where(test => test.IsTestAssembly)
                    .Select(test => NormalizeAssemblyName(test.Name))
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
            string[] missingTestAssemblies =
                active.Request.RequiredAssemblies
                    .Except(discoveredTestAssemblies, StringComparer.Ordinal)
                    .ToArray();
            active.SetTestDiscovery(testsToRun?.TestCaseCount ?? 0, missingTestAssemblies);
            _store.WriteActive(active);
            Debug.Log($"Unity automation RunStarted {_token}: {active.DiscoveredTestCount} tests.");
        }

        public void RunFinished(ITestResultAdaptor result)
        {
            if (!TryReadActive(out UnityAutomationProtocol.ActiveState active))
            {
                Dispose();
                return;
            }

            string xmlPath = _store.GetTestResultPath(_token);
            string xmlProjectPath = UnityAutomationProtocol.ToProjectRelativePath(xmlPath);
            bool isSourceCurrent = UnityAutomationSourceSnapshot.TryVerifyCurrent(
                active.Request,
                out string sourceReason);
            string xmlFailure = TrySaveXml(result, ref xmlProjectPath);

            int total =
                result.PassCount +
                result.FailCount +
                result.SkipCount +
                result.InconclusiveCount;
            bool passed = TryEvaluate(
                result,
                active,
                total,
                xmlFailure,
                isSourceCurrent,
                sourceReason,
                out string reason);

            WriteTerminal(active, result, total, passed, reason, xmlProjectPath);
            LogOutcome(result, total, passed, reason);
            Dispose();
        }

        private string TrySaveXml(ITestResultAdaptor result, ref string xmlProjectPath)
        {
            try
            {
                Directory.CreateDirectory(_store.TestResultsDirectory);
                TestRunnerApi.SaveResultToFile(result, xmlProjectPath);
                return null;
            }
            catch (Exception exception)
            {
                xmlProjectPath = null;
                return
                    "The NUnit XML result could not be saved: " +
                    exception.Message;
            }
        }

        private void WriteTerminal(
            UnityAutomationProtocol.ActiveState active,
            ITestResultAdaptor result,
            int total,
            bool passed,
            string reason,
            string xmlProjectPath)
        {
            UnityAutomationProtocol.Result terminal =
                new UnityAutomationProtocol.Result(
                    active,
                    passed
                        ? UnityAutomationProtocol.PassedStatus
                        : UnityAutomationProtocol.FailedStatus,
                    reason,
                    UnityAutomationProtocol.UtcTimestamp(DateTime.UtcNow),
                    _compiledAssemblies);
            terminal.SetTestSummary(
                total,
                result.PassCount,
                result.FailCount,
                result.SkipCount,
                result.InconclusiveCount,
                result.Duration,
                xmlProjectPath);
            _store.WriteResult(terminal);
            _store.DeleteActiveIfToken(_token);
            _store.DeleteRequestIfToken(_token);
        }

        private void LogOutcome(ITestResultAdaptor result, int total, bool passed, string reason)
        {
            if (passed)
            {
                Debug.Log(
                    $"Unity automation tests passed for token {_token}: " +
                    $"{result.PassCount}/{total}.");
            }
            else
            {
                Debug.Log(
                    $"Unity automation tests failed for token {_token}: " +
                    reason);
            }
        }

        private static bool TryEvaluate(
            ITestResultAdaptor result,
            UnityAutomationProtocol.ActiveState active,
            int total,
            string xmlFailure,
            bool isSourceCurrent,
            string sourceReason,
            out string reason)
        {
            if (!isSourceCurrent)
            {
                reason = sourceReason;
            }
            else if (!active.HasTestDiscovery)
            {
                reason = "Test Runner discovery was not observed for this request.";
            }
            else if (!string.IsNullOrEmpty(xmlFailure))
            {
                reason = xmlFailure;
            }
            else if (active.MissingTestAssemblies.Length > 0)
            {
                reason =
                    "Requested test assemblies were absent from Test Runner " +
                    "discovery: " +
                    string.Join(", ", active.MissingTestAssemblies);
            }
            else if (active.DiscoveredTestCount <= 0 || total <= 0)
            {
                reason = "Unity Test Runner discovered zero matching tests.";
            }
            else if (result.FailCount > 0 ||
                     result.InconclusiveCount > 0)
            {
                reason =
                    $"Unity Test Runner reported {result.FailCount} failed " +
                    $"and {result.InconclusiveCount} inconclusive tests.";
            }
            else if (result.PassCount <= 0)
            {
                reason = "Unity Test Runner reported zero passed tests.";
            }
            else
            {
                reason = "Focused Unity Edit Mode tests passed.";
                return true;
            }

            return false;
        }

        public void TestStarted(ITestAdaptor test)
        {
            if (test == null || test.HasChildren || !TryReadActive(out _))
            {
                return;
            }

            Debug.Log($"Unity automation TestStarted {_token}: {test.FullName}");
        }

        public void TestFinished(ITestResultAdaptor result)
        {
            if (result == null ||
                result.Test == null ||
                result.Test.HasChildren ||
                !TryReadActive(
                    out UnityAutomationProtocol.ActiveState active))
            {
                return;
            }

            Debug.Log(
                $"Unity automation TestFinished {_token}: {result.FullName} [{result.ResultState}]");

            if (result.TestStatus != TestStatus.Failed)
            {
                return;
            }

            active.AddTestFailure(
                new UnityAutomationProtocol.TestFailure(
                    result.FullName,
                    result.ResultState,
                    result.Message,
                    result.StackTrace));
            _store.WriteActive(active);
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _api.UnregisterCallbacks(this);
            UnityEngine.Object.DestroyImmediate(_api);
            _completed?.Invoke();
        }

        private bool TryReadActive(out UnityAutomationProtocol.ActiveState active)
        {
            return _store.TryReadActive(out active, out _) &&
                   active.Request != null &&
                   active.Request.Token == _token &&
                   active.Stage == UnityAutomationProtocol.TestingStage;
        }

        private static IEnumerable<ITestAdaptor> EnumerateTests(ITestAdaptor root)
        {
            if (root == null)
            {
                yield break;
            }

            yield return root;
            if (!root.HasChildren)
            {
                yield break;
            }

            foreach (ITestAdaptor child in root.Children)
            {
                foreach (ITestAdaptor descendant in
                         EnumerateTests(child))
                {
                    yield return descendant;
                }
            }
        }

        private static string NormalizeAssemblyName(string name)
        {
            return name != null &&
                   name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                ? name.Substring(0, name.Length - 4)
                : name;
        }
    }
}
