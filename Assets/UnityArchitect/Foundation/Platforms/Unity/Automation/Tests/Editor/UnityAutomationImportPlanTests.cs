using System;
using NUnit.Framework;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    public sealed class UnityAutomationImportPlanTests
    {
        [Test]
        public void ImportOptions_WhenRead_DoNotForceSynchronousImport()
        {
            Assert.That(
                HasOption(
                    UnityAutomationImportPlan.RefreshOptions,
                    ImportAssetOptions.ForceSynchronousImport),
                Is.False);
            Assert.That(
                HasOption(
                    UnityAutomationImportPlan.SourceImportOptions,
                    ImportAssetOptions.ForceSynchronousImport),
                Is.False);
            Assert.That(
                HasOption(
                    UnityAutomationImportPlan.RefreshOptions,
                    ImportAssetOptions.ForceUpdate),
                Is.True);
            Assert.That(
                HasOption(
                    UnityAutomationImportPlan.SourceImportOptions,
                    ImportAssetOptions.ForceUpdate),
                Is.True);
        }

        [Test]
        public void GetSourcePaths_WhenEntriesAreMixed_ReturnsImportablePaths()
        {
            UnityAutomationProtocol.SourceEntry[] entries =
            {
                CreateEntry("Assets/Example.cs", true),
                CreateEntry("Assets/Example.cs", true),
                CreateEntry("Assets/Example.cs.meta", true),
                CreateEntry("Assets/Deleted.cs", false),
                CreateEntry("Packages/com.example/Runtime/Example.cs", true),
                CreateEntry("Packages/manifest.json", true),
                CreateEntry("ProjectSettings/ProjectSettings.asset", true)
            };
            UnityAutomationProtocol.Request request = CreateRequest(entries);

            string[] paths =
                UnityAutomationImportPlan.GetSourcePaths(request);

            Assert.That(
                paths,
                Is.EqualTo(
                    new[]
                    {
                        "Assets/Example.cs",
                        "Packages/com.example/Runtime/Example.cs"
                    }));
        }

        [Test]
        public void GetSourcePaths_WhenRequestIsNull_Throws()
        {
            Assert.That(
                () => UnityAutomationImportPlan.GetSourcePaths(null),
                Throws.ArgumentNullException);
        }

        private static bool HasOption(
            ImportAssetOptions options,
            ImportAssetOptions expected)
        {
            return (options & expected) == expected;
        }

        private static UnityAutomationProtocol.SourceEntry CreateEntry(
            string path,
            bool exists)
        {
            return new UnityAutomationProtocol.SourceEntry(
                path,
                exists,
                exists ? new string('a', 64) : null);
        }

        private static UnityAutomationProtocol.Request CreateRequest(
            UnityAutomationProtocol.SourceEntry[] entries)
        {
            return new UnityAutomationProtocol.Request(
                "0123456789abcdef0123456789abcdef",
                UnityAutomationProtocol.CompileOperation,
                UnityAutomationSourceSnapshot.ComputeAggregateHash(entries),
                entries,
                new[] { "Tests" },
                null,
                Array.Empty<string>(),
                60,
                UnityAutomationProtocol.UtcTimestamp(DateTime.UtcNow));
        }
    }
}
