using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Execution;
using NUnit.Framework.Internal.Filters;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static partial class UnityAutomationNUnitContractRunner
    {
        private static bool IsUnityTestToolsAttribute(CustomAttributeData attribute)
        {
            return IsUnityTestToolsNamespace(attribute.AttributeType.Namespace);
        }

        private static bool IsUnsupportedAttribute(CustomAttributeData attribute)
        {
            if (IsUnityTestToolsAttribute(attribute))
            {
                return true;
            }

            string fullName = attribute.AttributeType.FullName;
            return fullName == "NUnit.Framework.ApartmentAttribute" ||
                   fullName == "NUnit.Framework.LevelOfParallelismAttribute" ||
                   fullName == "NUnit.Framework.ParallelizableAttribute" ||
                   fullName == "NUnit.Framework.RequiresThreadAttribute";
        }

        private static bool IsUnityTestToolsNamespace(string value)
        {
            return value == UnityEngineTestToolsNamespace ||
                   value == UnityEditorTestToolsNamespace ||
                   (value != null &&
                    (value.StartsWith(
                         UnityEngineTestToolsNamespace + ".",
                         StringComparison.Ordinal) ||
                     value.StartsWith(
                         UnityEditorTestToolsNamespace + ".",
                         StringComparison.Ordinal)));
        }

        private static DateTime ParseDeadlineUtc(UnityAutomationProtocol.Request request)
        {
            DateTime requestedUtc = DateTime.Parse(
                request.RequestedUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal |
                DateTimeStyles.AdjustToUniversal);
            return requestedUtc.AddSeconds(request.TimeoutSeconds);
        }

        private static int GetRemainingMilliseconds(DateTime deadlineUtc)
        {
            double remaining =
                (deadlineUtc - DateTime.UtcNow).TotalMilliseconds;
            return remaining <= 0d
                ? 0
                : (int)Math.Min(int.MaxValue, Math.Ceiling(remaining));
        }

        private static ITestFilter CreateFilter(IReadOnlyCollection<ITest> tests)
        {
            ITestFilter[] filters = tests
                .Select(test => (ITestFilter)new FullNameFilter( test.FullName))
                .ToArray();
            return filters.Length == 1
                ? filters[0]
                : new OrFilter(filters);
        }

        private static IEnumerable<ITest> EnumerateTests(ITest root)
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

            foreach (ITest child in root.Tests)
            {
                foreach (ITest descendant in EnumerateTests(child))
                {
                    yield return descendant;
                }
            }
        }

        private static int ResultTotal(ITestResult result)
        {
            return result.PassCount +
                   result.FailCount +
                   result.SkipCount +
                   result.InconclusiveCount;
        }

        private static IEnumerable<UnityAutomationProtocol.TestFailure>
            CollectFailures(ITestResult root)
        {
            if (root == null)
            {
                yield break;
            }

            if (!root.HasChildren &&
                root.ResultState.Status != TestStatus.Passed)
            {
                yield return new UnityAutomationProtocol.TestFailure(
                    root.FullName,
                    root.ResultState.ToString(),
                    root.Message,
                    root.StackTrace);
            }

            if (!root.HasChildren)
            {
                yield break;
            }

            foreach (ITestResult child in root.Children)
            {
                foreach (UnityAutomationProtocol.TestFailure failure in
                         CollectFailures(child))
                {
                    yield return failure;
                }
            }
        }

        private static void WriteXml(string token, RunTotals totals, string path)
        {
            TNode root = new TNode("test-run");
            root.AddAttribute("id", token);
            root.AddAttribute("testcasecount", totals.Discovered.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute("total", totals.Total.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute("passed", totals.Passed.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute("failed", totals.Failed.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute("skipped", totals.Skipped.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute("inconclusive", totals.Inconclusive.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute("duration", totals.Duration.ToString("R", CultureInfo.InvariantCulture));
            root.AddAttribute(
                "result",
                totals.Failed == 0 && totals.Skipped == 0 && totals.Inconclusive == 0 ? "Passed" : "Failed");
            foreach (ITestResult result in totals.AssemblyResults)
            {
                root.ChildNodes.Add(result.ToXml(true));
            }

            UnityAutomationFileStore.WriteTextAtomic(path, root.OuterXml + "\n");
        }

        private sealed class RunTotals
        {
            public List<ITestResult> AssemblyResults { get; } = new();
            public List<UnityAutomationProtocol.TestFailure> Failures { get; } = new();
            public int Discovered { get; private set; }
            public int Total { get; private set; }
            public int Passed { get; private set; }
            public int Failed { get; private set; }
            public int Skipped { get; private set; }
            public int Inconclusive { get; private set; }
            public double Duration { get; private set; }

            public void Add(ITestResult result, int selectedCount)
            {
                AssemblyResults.Add(result);
                Discovered += selectedCount;
                Total += ResultTotal(result);
                Passed += result.PassCount;
                Failed += result.FailCount;
                Skipped += result.SkipCount;
                Inconclusive += result.InconclusiveCount;
                Duration += result.Duration;
                Failures.AddRange(CollectFailures(result));
            }
        }

        internal sealed class RunResult
        {
            public RunResult(
                bool succeeded,
                string reason,
                int discovered,
                int total,
                int passed,
                int failed,
                int skipped,
                int inconclusive,
                double duration,
                UnityAutomationProtocol.TestFailure[] failures,
                string xmlPath)
            {
                Succeeded = succeeded;
                Reason = reason;
                Discovered = discovered;
                Total = total;
                Passed = passed;
                Failed = failed;
                Skipped = skipped;
                Inconclusive = inconclusive;
                Duration = duration;
                Failures = failures;
                XmlPath = xmlPath;
            }

            public bool Succeeded { get; }
            public string Reason { get; }
            public int Discovered { get; }
            public int Total { get; }
            public int Passed { get; }
            public int Failed { get; }
            public int Skipped { get; }
            public int Inconclusive { get; }
            public double Duration { get; }
            public UnityAutomationProtocol.TestFailure[] Failures { get; }
            public string XmlPath { get; }

            public static RunResult Failure(string reason)
            {
                return new RunResult(
                    false,
                    reason,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0d,
                    Array.Empty<UnityAutomationProtocol.TestFailure>(),
                    null);
            }
        }

        private sealed class FixtureBinding
        {
            public FixtureBinding(Assembly assembly, Type fixtureType)
            {
                Assembly = assembly;
                FixtureType = fixtureType;
            }

            public Assembly Assembly { get; }
            public Type FixtureType { get; }
        }

        private sealed class ImmediateWorkItemDispatcher :
            IWorkItemDispatcher
        {
            public static readonly ImmediateWorkItemDispatcher Instance =
                new();

            public void Dispatch(WorkItem workItem)
            {
                workItem.Execute();
            }

            public void CancelRun(bool force)
            {
            }
        }
    }
}
