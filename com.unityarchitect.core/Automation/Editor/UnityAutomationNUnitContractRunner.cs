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
    internal static partial class UnityAutomationNUnitContractRunner
    {
        private const string UnityEngineTestToolsNamespace =
            "UnityEngine.TestTools";
        private const string UnityEditorTestToolsNamespace =
            "UnityEditor.TestTools";
        private const string ContextContractProperty =
            "UnityArchitect.NUnitContract";
        private const string ContextFreeContract = "ContextFree";

        public static RunResult Execute(UnityAutomationProtocol.Request request, string xmlPath)
        {
            try
            {
                return ExecuteValidated(request, xmlPath);
            }
            catch (Exception exception)
            {
                Exception failure = exception.GetBaseException();
                return RunResult.Failure("The NUnit contract runner failed: " + failure.Message);
            }
        }

        internal static bool TryValidateFixtureType(Type fixtureType, out string reason)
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
                if (!TryValidateFixtureLevel(fixtureType, current, out reason))
                {
                    return false;
                }
            }

            return TryValidateContextDeclaration(fixtureType, out reason);
        }

        private static bool TryValidateFixtureLevel(Type fixtureType, Type current, out string reason)
        {
            Type unsupportedInterface = current
                .GetInterfaces()
                .FirstOrDefault(value => IsUnityTestToolsNamespace( value.Namespace));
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
                if (!TryValidateFixtureMethod(current, method, out reason))
                {
                    return false;
                }
            }

            reason = null;
            return true;
        }

        private static bool TryValidateFixtureMethod(Type current, MethodInfo method, out string reason)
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
                .Any(attribute => attribute.AttributeType.Namespace == "NUnit.Framework");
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

            reason = null;
            return true;
        }

        private static bool TryValidateContextDeclaration(Type fixtureType, out string reason)
        {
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

        internal static bool IsWithinFixture(string testFullName, string fixtureFullName)
        {
            return testFullName != null &&
                   fixtureFullName != null &&
                   (testFullName == fixtureFullName ||
                    testFullName.StartsWith(
                        fixtureFullName + ".",
                        StringComparison.Ordinal));
        }

        private static RunResult ExecuteValidated(UnityAutomationProtocol.Request request, string xmlPath)
        {
            if (request == null ||
                request.TestNames == null ||
                request.TestNames.Length == 0)
            {
                return RunResult.Failure("The NUnit contract runner requires exact fixture names.");
            }

            if (request.TestNames.Any(
                    value => value.IndexOfAny(
                        new[] { '*', '?' }) >= 0))
            {
                return RunResult.Failure("The NUnit contract runner does not accept wildcard " + "fixture names.");
            }

            Assembly[] requiredAssemblies = ResolveRequiredAssemblies(
                request.RequiredAssemblies,
                out string assemblyReason);
            if (requiredAssemblies == null)
            {
                return RunResult.Failure(assemblyReason);
            }

            RunResult bindFailure = TryBindFixtures(
                request,
                requiredAssemblies,
                out Dictionary<Assembly, List<string>> fixturesByAssembly);
            if (bindFailure != null)
            {
                return bindFailure;
            }

            DateTime deadlineUtc = ParseDeadlineUtc(request);
            RunTotals totals = new();

            foreach (KeyValuePair<Assembly, List<string>> pair in
                     fixturesByAssembly.OrderBy(
                         value => value.Key.GetName().Name,
                         StringComparer.Ordinal))
            {
                int remainingMilliseconds = GetRemainingMilliseconds(deadlineUtc);
                if (remainingMilliseconds <= 0)
                {
                    return RunResult.Failure("The NUnit contract request expired before execution.");
                }

                RunResult assemblyFailure = ExecuteAssembly(pair.Key, pair.Value, remainingMilliseconds, totals);
                if (assemblyFailure != null)
                {
                    return assemblyFailure;
                }

                if (DateTime.UtcNow > deadlineUtc)
                {
                    return RunResult.Failure("The NUnit contract request timed out during execution.");
                }
            }

            return CreateRunResult(request.Token, xmlPath, totals);
        }

        private static RunResult ExecuteAssembly(
            Assembly assembly,
            List<string> fixtureNames,
            int remainingMilliseconds,
            RunTotals totals)
        {
            IDictionary<string, object> settings =
                new Dictionary<string, object>
                {
                    ["DefaultTimeout"] = remainingMilliseconds,
                    ["NumberOfTestWorkers"] = 0,
                    ["WorkDirectory"] = Directory.GetCurrentDirectory()
                };
            ITest loadedTest = new DefaultTestAssemblyBuilder().Build(assembly, settings);
            if (loadedTest == null)
            {
                return RunResult.Failure(
                    $"NUnit could not load assembly " +
                    $"'{assembly.GetName().Name}'.");
            }

            List<ITest> selectedTests = EnumerateTests(loadedTest)
                .Where(test => !test.HasChildren)
                .Where(test => fixtureNames.Any( fixtureName => IsWithinFixture( test.FullName, fixtureName)))
                .GroupBy(test => test.FullName, StringComparer.Ordinal)
                .Select(group => group.First())
                .ToList();
            foreach (string fixtureName in fixtureNames)
            {
                if (!selectedTests.Any(test => IsWithinFixture( test.FullName, fixtureName)))
                {
                    return RunResult.Failure(
                        $"NUnit discovered zero tests for fixture " +
                        $"'{fixtureName}'.");
                }
            }

            ITestFilter filter = CreateFilter(selectedTests);
            int selectedCount = selectedTests.Count(filter.Pass);
            if (selectedCount <= 0 ||
                selectedCount != selectedTests.Count)
            {
                return RunResult.Failure(
                    $"NUnit discovery for assembly " +
                    $"'{assembly.GetName().Name}' was incomplete: " +
                    $"selected {selectedCount} of " +
                    $"{selectedTests.Count} exact tests.");
            }

            if (!(loadedTest is TestSuite suite))
            {
                return RunResult.Failure(
                    $"NUnit assembly '{assembly.GetName().Name}' did not " +
                    "produce an executable test suite.");
            }

            ITestResult result = ExecuteSuite(suite, filter, remainingMilliseconds);
            totals.Add(result, selectedCount);
            return null;
        }

        private static ITestResult ExecuteSuite(TestSuite suite, ITestFilter filter, int remainingMilliseconds)
        {
            CompositeWorkItem workItem = new CompositeWorkItem(suite, filter);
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
                SynchronizationContext.SetSynchronizationContext(previousContext);
            }

            return workItem.Result;
        }

        private static RunResult CreateRunResult(string token, string xmlPath, RunTotals totals)
        {
            bool succeeded =
                totals.Discovered > 0 &&
                totals.Total == totals.Discovered &&
                totals.Passed == totals.Total &&
                totals.Failed == 0 &&
                totals.Skipped == 0 &&
                totals.Inconclusive == 0;
            string reason = succeeded
                ? "Focused NUnit contract tests passed."
                : $"NUnit contract tests reported {totals.Failed} failed, " +
                  $"{totals.Skipped} skipped, and {totals.Inconclusive} inconclusive " +
                  $"tests from {totals.Discovered} discovered tests.";

            string projectXmlPath;
            try
            {
                WriteXml(token, totals, xmlPath);
                projectXmlPath = UnityAutomationProtocol.ToProjectRelativePath(xmlPath);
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
                totals.Discovered,
                totals.Total,
                totals.Passed,
                totals.Failed,
                totals.Skipped,
                totals.Inconclusive,
                totals.Duration,
                totals.Failures.Take(UnityAutomationProtocol.MaximumTestFailures).ToArray(),
                projectXmlPath);
        }

        private static RunResult TryBindFixtures(
            UnityAutomationProtocol.Request request,
            Assembly[] requiredAssemblies,
            out Dictionary<Assembly, List<string>> fixturesByAssembly)
        {
            fixturesByAssembly = new Dictionary<Assembly, List<string>>();
            foreach (string fixtureName in request.TestNames)
            {
                FixtureBinding[] bindings = requiredAssemblies
                    .Select(assembly => new FixtureBinding( assembly, assembly.GetType( fixtureName, false, false)))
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

                if (!fixturesByAssembly.TryGetValue(binding.Assembly, out List<string> fixtureNames))
                {
                    fixtureNames = new List<string>();
                    fixturesByAssembly.Add(binding.Assembly, fixtureNames);
                }

                fixtureNames.Add(fixtureName);
            }

            return null;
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
                    .Where(assembly => assembly.GetName().Name == name)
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

        private static bool TryValidateAssembly(Assembly assembly, out string reason)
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
    }
}
