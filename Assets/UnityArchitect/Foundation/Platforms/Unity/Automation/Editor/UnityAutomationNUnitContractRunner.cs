using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using NUnit.Framework.Api;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Execution;
using NUnit.Framework.Internal.Filters;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static class UnityAutomationNUnitContractRunner
    {
        private const string UnityEngineTestToolsNamespace =
            "UnityEngine.TestTools";
        private const string UnityEditorTestToolsNamespace =
            "UnityEditor.TestTools";
        private const string ContextContractProperty =
            "UnityArchitect.NUnitContract";
        private const string ContextFreeContract = "ContextFree";

        public static RunResult Execute(
            UnityAutomationProtocol.Request request,
            string xmlPath)
        {
            try
            {
                return ExecuteValidated(request, xmlPath);
            }
            catch (Exception exception)
            {
                Exception failure = exception.GetBaseException();
                return RunResult.Failure(
                    "The NUnit contract runner failed: " +
                    failure.Message);
            }
        }

        internal static bool TryValidateFixtureType(
            Type fixtureType,
            out string reason)
        {
            if (fixtureType == null)
            {
                reason = "The requested fixture type is missing.";
                return false;
            }

            for (Type current = fixtureType;
                 current != null && current != typeof(object);
                 current = current.BaseType)
            {
                Type unsupportedInterface = current
                    .GetInterfaces()
                    .FirstOrDefault(
                        value => IsUnityTestToolsNamespace(
                            value.Namespace));
                if (unsupportedInterface != null)
                {
                    reason =
                        $"Fixture '{fixtureType.FullName}' uses unsupported " +
                        $"Unity test interface " +
                        $"'{unsupportedInterface.FullName}'.";
                    return false;
                }

                CustomAttributeData unsupportedTypeAttribute = current
                    .GetCustomAttributesData()
                    .FirstOrDefault(IsUnsupportedAttribute);
                if (unsupportedTypeAttribute != null)
                {
                    reason =
                        $"Fixture '{fixtureType.FullName}' uses unsupported " +
                        $"Unity test attribute " +
                        $"'{unsupportedTypeAttribute.AttributeType.FullName}'.";
                    return false;
                }

                foreach (MethodInfo method in current.GetMethods(
                             BindingFlags.DeclaredOnly |
                             BindingFlags.Instance |
                             BindingFlags.Static |
                             BindingFlags.Public |
                             BindingFlags.NonPublic))
                {
                    CustomAttributeData unsupportedMethodAttribute = method
                        .GetCustomAttributesData()
                        .FirstOrDefault(IsUnsupportedAttribute);
                    if (unsupportedMethodAttribute != null)
                    {
                        reason =
                            $"Method '{current.FullName}.{method.Name}' uses " +
                            $"unsupported Unity test attribute " +
                            $"'{unsupportedMethodAttribute.AttributeType.FullName}'.";
                        return false;
                    }

                    bool isNUnitTestMethod = method
                        .GetCustomAttributesData()
                        .Any(
                            attribute => attribute.AttributeType.Namespace ==
                                         "NUnit.Framework");
                    if (isNUnitTestMethod &&
                        typeof(IEnumerator).IsAssignableFrom(
                            method.ReturnType))
                    {
                        reason =
                            $"Method '{current.FullName}.{method.Name}' " +
                            "returns IEnumerator and requires Unity Test " +
                            "Runner lifecycle support.";
                        return false;
                    }
                }
            }

            // A plain NUnit signature cannot reveal context requirements in
            // called code. Require a reviewed declaration on this exact fixture,
            // not an inherited or assembly-wide opt-in.
            CustomAttributeData[] declarations = fixtureType
                .GetCustomAttributesData()
                .Where(attribute =>
                    attribute.AttributeType == typeof(NUnit.Framework.PropertyAttribute) &&
                    attribute.ConstructorArguments.Count == 2 &&
                    Equals(attribute.ConstructorArguments[0].Value, ContextContractProperty))
                .ToArray();
            if (declarations.Length != 1 ||
                !Equals(declarations[0].ConstructorArguments[1].Value, ContextFreeContract))
            {
                reason =
                    $"Fixture '{fixtureType.FullName}' requires exactly one direct " +
                    $"[Property(\"{ContextContractProperty}\", \"{ContextFreeContract}\")] " +
                    "declaration after reviewing all tests, setup, teardown and called code. " +
                    "Use --runner unity-test-runner when context compatibility is unknown " +
                    "or Unity SynchronizationContext/PlayerLoop is required.";
                return false;
            }

            reason = null;
            return true;
        }

        internal static bool IsWithinFixture(
            string testFullName,
            string fixtureFullName)
        {
            return testFullName != null &&
                   fixtureFullName != null &&
                   (testFullName == fixtureFullName ||
                    testFullName.StartsWith(
                        fixtureFullName + ".",
                        StringComparison.Ordinal));
        }

        private static RunResult ExecuteValidated(
            UnityAutomationProtocol.Request request,
            string xmlPath)
        {
            if (request == null ||
                request.TestNames == null ||
                request.TestNames.Length == 0)
            {
                return RunResult.Failure(
                    "The NUnit contract runner requires exact fixture names.");
            }

            if (request.TestNames.Any(
                    value => value.IndexOfAny(
                        new[] { '*', '?' }) >= 0))
            {
                return RunResult.Failure(
                    "The NUnit contract runner does not accept wildcard " +
                    "fixture names.");
            }

            Assembly[] requiredAssemblies = ResolveRequiredAssemblies(
                request.RequiredAssemblies,
                out string assemblyReason);
            if (requiredAssemblies == null)
            {
                return RunResult.Failure(assemblyReason);
            }

            Dictionary<Assembly, List<string>> fixturesByAssembly = new();
            foreach (string fixtureName in request.TestNames)
            {
                FixtureBinding[] bindings = requiredAssemblies
                    .Select(
                        assembly => new FixtureBinding(
                            assembly,
                            assembly.GetType(
                                fixtureName,
                                false,
                                false)))
                    .Where(binding => binding.FixtureType != null)
                    .ToArray();
                if (bindings.Length != 1)
                {
                    return RunResult.Failure(
                        bindings.Length == 0
                            ? $"Fixture '{fixtureName}' was not found in the " +
                              "required assemblies."
                            : $"Fixture '{fixtureName}' is ambiguous across " +
                              "the required assemblies.");
                }

                FixtureBinding binding = bindings[0];
                if (!TryValidateAssembly(
                        binding.Assembly,
                        out string validationReason) ||
                    !TryValidateFixtureType(
                        binding.FixtureType,
                        out validationReason))
                {
                    return RunResult.Failure(validationReason);
                }

                if (!fixturesByAssembly.TryGetValue(
                        binding.Assembly,
                        out List<string> fixtureNames))
                {
                    fixtureNames = new List<string>();
                    fixturesByAssembly.Add(
                        binding.Assembly,
                        fixtureNames);
                }

                fixtureNames.Add(fixtureName);
            }

            DateTime deadlineUtc = ParseDeadlineUtc(request);
            List<ITestResult> assemblyResults = new();
            List<UnityAutomationProtocol.TestFailure> failures = new();
            int discovered = 0;
            int total = 0;
            int passed = 0;
            int failed = 0;
            int skipped = 0;
            int inconclusive = 0;
            double duration = 0d;

            foreach (KeyValuePair<Assembly, List<string>> pair in
                     fixturesByAssembly.OrderBy(
                         value => value.Key.GetName().Name,
                         StringComparer.Ordinal))
            {
                int remainingMilliseconds = GetRemainingMilliseconds(
                    deadlineUtc);
                if (remainingMilliseconds <= 0)
                {
                    return RunResult.Failure(
                        "The NUnit contract request expired before execution.");
                }

                IDictionary<string, object> settings =
                    new Dictionary<string, object>
                    {
                        ["DefaultTimeout"] = remainingMilliseconds,
                        ["NumberOfTestWorkers"] = 0,
                        ["WorkDirectory"] = Directory.GetCurrentDirectory()
                    };
                ITest loadedTest = new DefaultTestAssemblyBuilder().Build(
                    pair.Key,
                    settings);
                if (loadedTest == null)
                {
                    return RunResult.Failure(
                        $"NUnit could not load assembly " +
                        $"'{pair.Key.GetName().Name}'.");
                }

                List<ITest> selectedTests = EnumerateTests(loadedTest)
                    .Where(test => !test.HasChildren)
                    .Where(
                        test => pair.Value.Any(
                            fixtureName => IsWithinFixture(
                                test.FullName,
                                fixtureName)))
                    .GroupBy(test => test.FullName, StringComparer.Ordinal)
                    .Select(group => group.First())
                    .ToList();
                foreach (string fixtureName in pair.Value)
                {
                    if (!selectedTests.Any(
                            test => IsWithinFixture(
                                test.FullName,
                                fixtureName)))
                    {
                        return RunResult.Failure(
                            $"NUnit discovered zero tests for fixture " +
                            $"'{fixtureName}'.");
                    }
                }

                ITestFilter filter = CreateFilter(selectedTests);
                int selectedCount = selectedTests.Count(
                    filter.Pass);
                if (selectedCount <= 0 ||
                    selectedCount != selectedTests.Count)
                {
                    return RunResult.Failure(
                        $"NUnit discovery for assembly " +
                        $"'{pair.Key.GetName().Name}' was incomplete: " +
                        $"selected {selectedCount} of " +
                        $"{selectedTests.Count} exact tests.");
                }

                if (!(loadedTest is TestSuite suite))
                {
                    return RunResult.Failure(
                        $"NUnit assembly '{pair.Key.GetName().Name}' did not " +
                        "produce an executable test suite.");
                }

                CompositeWorkItem workItem = new CompositeWorkItem(
                    suite,
                    filter);
                TestExecutionContext context = new TestExecutionContext
                {
                    Dispatcher = ImmediateWorkItemDispatcher.Instance,
                    IsSingleThreaded = true,
                    TestCaseTimeout = remainingMilliseconds,
                    WorkDirectory = Directory.GetCurrentDirectory()
                };
                workItem.InitializeContext(context);
                SynchronizationContext previousContext =
                    SynchronizationContext.Current;
                try
                {
                    SynchronizationContext.SetSynchronizationContext(null);
                    workItem.Execute();
                }
                finally
                {
                    SynchronizationContext.SetSynchronizationContext(
                        previousContext);
                }

                ITestResult result = workItem.Result;
                assemblyResults.Add(result);
                discovered += selectedCount;
                total += ResultTotal(result);
                passed += result.PassCount;
                failed += result.FailCount;
                skipped += result.SkipCount;
                inconclusive += result.InconclusiveCount;
                duration += result.Duration;
                failures.AddRange(CollectFailures(result));

                if (DateTime.UtcNow > deadlineUtc)
                {
                    return RunResult.Failure(
                        "The NUnit contract request timed out during execution.");
                }
            }

            bool succeeded =
                discovered > 0 &&
                total == discovered &&
                passed == total &&
                failed == 0 &&
                skipped == 0 &&
                inconclusive == 0;
            string reason = succeeded
                ? "Focused NUnit contract tests passed."
                : $"NUnit contract tests reported {failed} failed, " +
                  $"{skipped} skipped, and {inconclusive} inconclusive " +
                  $"tests from {discovered} discovered tests.";

            string projectXmlPath;
            try
            {
                WriteXml(
                    request.Token,
                    assemblyResults,
                    discovered,
                    total,
                    passed,
                    failed,
                    skipped,
                    inconclusive,
                    duration,
                    xmlPath);
                projectXmlPath = NormalizeProjectPath(xmlPath);
            }
            catch (Exception exception)
            {
                succeeded = false;
                reason =
                    "The NUnit XML result could not be saved: " +
                    exception.Message;
                projectXmlPath = null;
            }

            return new RunResult(
                succeeded,
                reason,
                discovered,
                total,
                passed,
                failed,
                skipped,
                inconclusive,
                duration,
                failures.Take(100).ToArray(),
                projectXmlPath);
        }

        private static Assembly[] ResolveRequiredAssemblies(
            IEnumerable<string> requiredAssemblyNames,
            out string reason)
        {
            Assembly[] loadedAssemblies = AppDomain.CurrentDomain
                .GetAssemblies()
                .Where(assembly => !assembly.IsDynamic)
                .ToArray();
            List<Assembly> requiredAssemblies = new();
            foreach (string name in requiredAssemblyNames)
            {
                Assembly[] matches = loadedAssemblies
                    .Where(
                        assembly => assembly.GetName().Name == name)
                    .ToArray();
                if (matches.Length != 1)
                {
                    reason =
                        matches.Length == 0
                            ? $"Required assembly '{name}' is not loaded."
                            : $"Required assembly '{name}' is loaded more " +
                              "than once.";
                    return null;
                }

                requiredAssemblies.Add(matches[0]);
            }

            reason = null;
            return requiredAssemblies.ToArray();
        }

        private static bool TryValidateAssembly(
            Assembly assembly,
            out string reason)
        {
            CustomAttributeData unsupportedAttribute = assembly
                .GetCustomAttributesData()
                .FirstOrDefault(IsUnsupportedAttribute);
            if (unsupportedAttribute != null)
            {
                reason =
                    $"Assembly '{assembly.GetName().Name}' uses unsupported " +
                    $"Unity test attribute " +
                    $"'{unsupportedAttribute.AttributeType.FullName}'.";
                return false;
            }

            reason = null;
            return true;
        }

        private static bool IsUnityTestToolsAttribute(
            CustomAttributeData attribute)
        {
            return IsUnityTestToolsNamespace(
                attribute.AttributeType.Namespace);
        }

        private static bool IsUnsupportedAttribute(
            CustomAttributeData attribute)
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

        private static DateTime ParseDeadlineUtc(
            UnityAutomationProtocol.Request request)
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

        private static ITestFilter CreateFilter(
            IReadOnlyCollection<ITest> tests)
        {
            ITestFilter[] filters = tests
                .Select(
                    test => (ITestFilter)new FullNameFilter(
                        test.FullName))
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

        private static void WriteXml(
            string token,
            IEnumerable<ITestResult> results,
            int discovered,
            int total,
            int passed,
            int failed,
            int skipped,
            int inconclusive,
            double duration,
            string path)
        {
            TNode root = new TNode("test-run");
            root.AddAttribute("id", token);
            root.AddAttribute(
                "testcasecount",
                discovered.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute(
                "total",
                total.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute(
                "passed",
                passed.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute(
                "failed",
                failed.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute(
                "skipped",
                skipped.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute(
                "inconclusive",
                inconclusive.ToString(CultureInfo.InvariantCulture));
            root.AddAttribute(
                "duration",
                duration.ToString("R", CultureInfo.InvariantCulture));
            root.AddAttribute(
                "result",
                failed == 0 && skipped == 0 && inconclusive == 0
                    ? "Passed"
                    : "Failed");
            foreach (ITestResult result in results)
            {
                root.ChildNodes.Add(result.ToXml(true));
            }

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporaryPath = Path.Combine(
                directory ?? string.Empty,
                $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
            try
            {
                File.WriteAllText(
                    temporaryPath,
                    root.OuterXml + "\n",
                    new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Replace(temporaryPath, path, null);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }

        private static string NormalizeProjectPath(string fullPath)
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            string relativePath = Path.GetFullPath(fullPath)
                .Substring(projectRoot.Length)
                .TrimStart(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);
            return relativePath.Replace('\\', '/');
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
            public FixtureBinding(
                Assembly assembly,
                Type fixtureType)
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
