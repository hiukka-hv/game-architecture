using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Diagnostics;

namespace UnityArchitect.Platforms.Unity.Diagnostics.Tests
{
    [TestFixture]
    public sealed class RuntimeDebugPageRegistryTests
    {
        [Test]
        public void Registry_OrdersProvidersWithoutCreatingPages()
        {
            TestProvider providerC = new TestProvider("c", "Alpha", 20);
            TestProvider providerB = new TestProvider("b", "Beta", 10);
            TestProvider providerA = new TestProvider("a", "Alpha", 10);

            RuntimeDebugPageRegistry registry =
                new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[]
                    {
                        providerC,
                        providerB,
                        providerA,
                    });

            Assert.That(registry.Count, Is.EqualTo(3));
            Assert.That(registry.GetId(0), Is.EqualTo("a"));
            Assert.That(registry.GetId(1), Is.EqualTo("b"));
            Assert.That(registry.GetId(2), Is.EqualTo("c"));
            Assert.That(providerA.CreateCount, Is.Zero);
            Assert.That(providerB.CreateCount, Is.Zero);
            Assert.That(providerC.CreateCount, Is.Zero);
        }

        [Test]
        public void Registry_GroupsProvidersWithoutBreakingLegacyProviders()
        {
            GroupedTestProvider logs = new GroupedTestProvider(
                "logs",
                "Logs",
                0,
                DebugPageGroup.Logs);
            TestProvider module = new TestProvider(
                "module",
                "Module",
                0);
            GroupedTestProvider overview = new GroupedTestProvider(
                "overview",
                "Overview",
                0,
                DebugPageGroup.Overview);
            GroupedTestProvider data = new GroupedTestProvider(
                "data",
                "Data",
                0,
                DebugPageGroup.Data);

            RuntimeDebugPageRegistry registry =
                new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[]
                    {
                        logs,
                        module,
                        overview,
                        data,
                    });

            Assert.That(registry.GroupCount, Is.EqualTo(4));
            Assert.That(
                registry.GetGroupAt(0),
                Is.EqualTo(DebugPageGroup.Overview));
            Assert.That(
                registry.GetGroup(0),
                Is.EqualTo(DebugPageGroup.Overview));
            Assert.That(
                registry.GetGroup(1),
                Is.EqualTo(DebugPageGroup.Modules));
            Assert.That(
                registry.GetGroup(2),
                Is.EqualTo(DebugPageGroup.Data));
            Assert.That(
                registry.GetGroup(3),
                Is.EqualTo(DebugPageGroup.Logs));
            Assert.That(
                registry.GetPageCount(DebugPageGroup.Modules),
                Is.EqualTo(1));
            Assert.That(
                registry.GetPageIndex(DebugPageGroup.Data, 0),
                Is.EqualTo(2));
            Assert.That(overview.CreateCount, Is.Zero);
            Assert.That(module.CreateCount, Is.Zero);
            Assert.That(data.CreateCount, Is.Zero);
            Assert.That(logs.CreateCount, Is.Zero);
        }

        [Test]
        public void Registry_WhenProviderGroupIsInvalid_RejectsBeforePageCreation()
        {
            GroupedTestProvider provider = new GroupedTestProvider(
                "invalid",
                "Invalid",
                0,
                (DebugPageGroup)999);

            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { provider }),
                Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(provider.CreateCount, Is.Zero);
        }

        [Test]
        public void Registry_RejectsInvalidProvidersBeforeCreatingAnyPage()
        {
            TestProvider first = new TestProvider("same", "First", 0);
            TestProvider duplicate = new TestProvider("SAME", "Second", 1);

            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { first, duplicate }),
                Throws.ArgumentException.With.Message.Contains(
                    "Duplicate debug provider id"));
            Assert.That(first.CreateCount, Is.Zero);
            Assert.That(duplicate.CreateCount, Is.Zero);

            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { null }),
                Throws.ArgumentException);
            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[]
                    {
                        new TestProvider(" ", "Missing Id", 0),
                    }),
                Throws.ArgumentException);
            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[]
                    {
                        new TestProvider("id", " ", 0),
                    }),
                Throws.ArgumentException);
        }

        [Test]
        public void Registry_CreatesSelectedPageOnceAndCachesIt()
        {
            TestProvider selected = new TestProvider("selected", "Selected", 0);
            TestProvider idle = new TestProvider("idle", "Idle", 1);
            RuntimeDebugPageRegistry registry =
                new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { idle, selected });

            DebugPage firstPage = registry.GetOrCreatePage(0);
            DebugPage secondPage = registry.GetOrCreatePage(0);

            Assert.That(secondPage, Is.SameAs(firstPage));
            Assert.That(selected.CreateCount, Is.EqualTo(1));
            Assert.That(idle.CreateCount, Is.Zero);
        }

        [TestCase(FailureMode.Throw)]
        [TestCase(FailureMode.ReturnNull)]
        [TestCase(FailureMode.ReturnMismatchedId)]
        public void Registry_ContainsAndCachesProviderFailure(
            FailureMode failureMode)
        {
            TestProvider provider = new TestProvider(
                "failing",
                "Failing",
                0,
                failureMode);
            List<Exception> reportedExceptions = new List<Exception>();
            RuntimeDebugPageRegistry registry =
                new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { provider },
                    reportedExceptions.Add);

            DebugPage firstPage = registry.GetOrCreatePage(0);
            DebugPage secondPage = registry.GetOrCreatePage(0);

            Assert.That(secondPage, Is.SameAs(firstPage));
            Assert.That(firstPage.Id, Is.EqualTo("failing"));
            Assert.That(firstPage.DisplayName, Is.EqualTo("Failing"));
            Assert.That(firstPage.Controls[0], Is.TypeOf<DebugHeader>());
            Assert.That(provider.CreateCount, Is.EqualTo(1));
            Assert.That(reportedExceptions, Has.Count.EqualTo(1));
        }

        [Test]
        public void Constructor_WhenIdsDifferOnlyByCase_Throws()
        {
            Assert.Throws<ArgumentException>(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[]
                    {
                        new TestProvider("Pool", "Pool", 0),
                        new TestProvider("pool", "Pool again", 1)
                    }));
        }

        [Test]
        public void GetOrCreatePage_WhenReporterThrows_StillReturnsErrorPage()
        {
            var registry = new RuntimeDebugPageRegistry(
                new IDebugPageProvider[] { new TestProvider("bad", "Bad", 0, FailureMode.Throw) },
                exception => throw new InvalidOperationException("reporter failed"));

            DebugPage page = registry.GetOrCreatePage(0);

            Assert.That(page.Id, Is.EqualTo("bad"));
        }

        public enum FailureMode
        {
            None,
            Throw,
            ReturnNull,
            ReturnMismatchedId,
        }

        private class TestProvider : IDebugPageProvider
        {
            private readonly FailureMode _failureMode;

            public string Id { get; }
            public string DisplayName { get; }
            public int Order { get; }
            public int CreateCount { get; private set; }

            public TestProvider(
                string id,
                string displayName,
                int order,
                FailureMode failureMode = FailureMode.None)
            {
                Id = id;
                DisplayName = displayName;
                Order = order;
                _failureMode = failureMode;
            }

            public DebugPage CreatePage()
            {
                CreateCount++;

                switch (_failureMode)
                {
                    case FailureMode.Throw:
                        throw new InvalidOperationException("Provider failed.");
                    case FailureMode.ReturnNull:
                        return null;
                    case FailureMode.ReturnMismatchedId:
                        return new DebugPageBuilder("other", "Other").Build();
                    default:
                        return new DebugPageBuilder(Id, DisplayName).Build();
                }
            }
        }

        private sealed class GroupedTestProvider :
            TestProvider,
            IDebugPageGroupProvider
        {
            public DebugPageGroup Group { get; }

            public GroupedTestProvider(
                string id,
                string displayName,
                int order,
                DebugPageGroup group)
                : base(id, displayName, order)
            {
                Group = group;
            }
        }
    }
}
