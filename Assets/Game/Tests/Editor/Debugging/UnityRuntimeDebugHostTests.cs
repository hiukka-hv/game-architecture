using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Diagnostics;

namespace Game.Debugging.Tests
{
    [TestFixture]
    [NUnit.Framework.Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class UnityRuntimeDebugHostTests
    {
        private readonly List<UnityEngine.Object> _ownedObjects =
            new List<UnityEngine.Object>();

        [Test]
        public void ActionRow_WhenCallerMutatesArray_KeepsValidatedButtons()
        {
            DebugButton button = new DebugButton("Run", token => System.Threading.Tasks.Task.CompletedTask);
            DebugButton[] source = { button };
            DebugActionRow row = new DebugActionRow("Actions", source);
            source[0] = null;
            Assert.That(row.Buttons[0], Is.SameAs(button));
            Assert.Throws<ArgumentException>(() => new DebugActionRow("Empty"));
            Assert.Throws<ArgumentException>(() => new DebugActionRow("Null", new DebugButton[] { null }));
        }

        [Test]
        public void SavePreview_WhenEnvelopeValid_ShowsDecodedPayloadAndChecksum()
        {
            byte[] payload = System.Text.Encoding.UTF8.GetBytes("{\"score\":42}");
            string checksum;
            using (System.Security.Cryptography.SHA256 hash = System.Security.Cryptography.SHA256.Create())
            {
                checksum = Convert.ToBase64String(hash.ComputeHash(payload));
            }
            string envelope = "{\"FormatVersion\":2,\"SchemaVersion\":1,\"Payload\":\"" +
                Convert.ToBase64String(payload) + "\",\"PayloadChecksum\":\"" + checksum + "\"}";
            MethodInfo decode = typeof(SaveDataDebugPageProvider).GetMethod("Decode",
                BindingFlags.Static | BindingFlags.NonPublic);
            string preview = (string)decode.Invoke(null,
                new object[] { System.Text.Encoding.UTF8.GetBytes(envelope) });
            StringAssert.Contains("checksum OK", preview);
            StringAssert.Contains("\"score\":42", preview);
            string corrupt = envelope.Replace(checksum, "invalid");
            string corruptPreview = (string)decode.Invoke(null,
                new object[] { System.Text.Encoding.UTF8.GetBytes(corrupt) });
            StringAssert.Contains("checksum INVALID", corruptPreview);
        }

        [Test]
        public void LogBuffer_WhenCapacityExceeded_BoundsSnapshotAndRedactsCredentials()
        {
            GameObject owner = new GameObject("LogBufferTest");
            _ownedObjects.Add(owner);
            UnityRuntimeLogBuffer buffer = owner.AddComponent<UnityRuntimeLogBuffer>();
            MethodInfo receive = typeof(UnityRuntimeLogBuffer).GetMethod("Receive",
                BindingFlags.Instance | BindingFlags.NonPublic);
            for (int index = 0; index < 210; index++)
            {
                receive.Invoke(buffer, new object[] { "message-" + index, string.Empty, LogType.Log });
            }
            string[] snapshot = buffer.Read();
            Assert.That(snapshot.Length, Is.EqualTo(200));
            StringAssert.Contains("message-10", snapshot[0]);
            StringAssert.Contains("message-209", snapshot[199]);
            receive.Invoke(buffer, new object[] { "api_key=test-secret-value", "trace", LogType.Error });
            string entry = buffer.Read()[199];
            StringAssert.DoesNotContain("test-secret-value", entry);
            StringAssert.Contains("redacted", entry);
            buffer.Clear();
            Assert.That(buffer.Read(), Is.Empty);
            Assert.That(snapshot.Length, Is.EqualTo(200));
        }

        [TearDown]
        public void TearDown()
        {
            for (int index = _ownedObjects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object ownedObject = _ownedObjects[index];

                if (ownedObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(ownedObject);
                }
            }

            _ownedObjects.Clear();
        }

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
        public void Host_RepeatedInitializationIsLazyAndDestructionCancelsLifetime()
        {
            RuntimeDebugConfig config = Own(
                ScriptableObject.CreateInstance<RuntimeDebugConfig>());
            GameObject gameObject = Own(new GameObject("RuntimeDebugHostTests"));
            UnityRuntimeDebugHost host =
                gameObject.AddComponent<UnityRuntimeDebugHost>();
            TestProvider provider = new TestProvider("test", "Test", 0);
            TestServiceProvider services = new TestServiceProvider(provider);

            host.Configure(config);
            host.Initialize(services);
            host.Initialize(services);

            Assert.That(provider.CreateCount, Is.Zero);

            CancellationTokenSource lifetime = GetShutdownSource(host);
            CancellationToken lifetimeToken = lifetime.Token;

            InvokeOnDestroy(host);
            Assert.That(
                () => InvokeOnDestroy(host),
                Throws.Nothing);

            Assert.That(lifetimeToken.IsCancellationRequested, Is.True);
        }

        [Test]
        public void Navigation_WhenSelectingAndMoving_WrapsWithoutOpeningPages()
        {
            RuntimeDebugNavigationState navigation =
                new RuntimeDebugNavigationState();

            Assert.That(navigation.TogglePicker(3), Is.True);
            Assert.That(navigation.SelectPage(2, 3), Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
            Assert.That(navigation.IsPickerOpen, Is.False);

            Assert.That(navigation.MoveSelection(1, 3), Is.True);
            Assert.That(navigation.SelectedPage, Is.Zero);
            Assert.That(navigation.MoveSelection(-1, 3), Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
        }

        [Test]
        public void Navigation_WhenDismissing_ClosesPickerBeforeHubOwner()
        {
            RuntimeDebugNavigationState navigation =
                new RuntimeDebugNavigationState();

            Assert.That(navigation.DismissPicker(), Is.False);
            Assert.That(navigation.TogglePicker(2), Is.True);
            Assert.That(navigation.DismissPicker(), Is.True);
            Assert.That(navigation.IsPickerOpen, Is.False);
            Assert.That(navigation.DismissPicker(), Is.False);
        }

        [Test]
        public void Navigation_WhenMovingWithinGroup_WrapsInsidePageRange()
        {
            RuntimeDebugNavigationState navigation =
                new RuntimeDebugNavigationState();

            navigation.SelectPage(3, 5);

            Assert.That(
                navigation.MoveSelection(1, 2, 2, 5),
                Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
            Assert.That(
                navigation.MoveSelection(-1, 2, 2, 5),
                Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(3));

            navigation.SelectPage(0, 5);

            Assert.That(
                navigation.MoveSelection(1, 2, 2, 5),
                Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
        }

        [Test]
        public void HostLayout_WhenCompact_StacksToolsAndScalesPageList()
        {
            float compactHeight =
                UnityRuntimeDebugHost.GetToolsHeight(639f);
            float wideHeight =
                UnityRuntimeDebugHost.GetToolsHeight(640f);

            Assert.That(
                UnityRuntimeDebugHost.MinimumTouchTarget,
                Is.GreaterThanOrEqualTo(56f));
            Assert.That(compactHeight, Is.GreaterThan(wideHeight));
            Assert.That(
                UnityRuntimeDebugHost.GetGroupColumnCount(248f),
                Is.EqualTo(4));
            Assert.That(
                UnityRuntimeDebugHost.GetGroupColumnCount(247f),
                Is.EqualTo(2));
            Assert.That(
                UnityRuntimeDebugHost.GetNavigationHeight(247f),
                Is.GreaterThan(
                    UnityRuntimeDebugHost.GetNavigationHeight(248f)));
            Assert.That(
                UnityRuntimeDebugHost.GetPageListContentHeight(12),
                Is.GreaterThan(
                    UnityRuntimeDebugHost.GetPageListContentHeight(3)));
            Assert.That(
                UnityRuntimeDebugHost.GetPageListContentHeight(0),
                Is.Zero);
        }

        private T Own<T>(T ownedObject)
            where T : UnityEngine.Object
        {
            _ownedObjects.Add(ownedObject);
            return ownedObject;
        }

        private static CancellationTokenSource GetShutdownSource(
            UnityRuntimeDebugHost host)
        {
            FieldInfo field = typeof(UnityRuntimeDebugHost).GetField(
                "_shutdownSource",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
            return (CancellationTokenSource)field.GetValue(host);
        }

        private static void InvokeOnDestroy(
            UnityRuntimeDebugHost host)
        {
            MethodInfo method = typeof(UnityRuntimeDebugHost).GetMethod(
                "OnDestroy",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            method.Invoke(host, null);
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

        private sealed class TestServiceProvider : IServiceProvider
        {
            private readonly IReadOnlyList<IDebugPageProvider> _providers;

            public TestServiceProvider(params IDebugPageProvider[] providers)
            {
                _providers = providers;
            }

            public object GetService(Type serviceType)
            {
                return serviceType == typeof(IReadOnlyList<IDebugPageProvider>)
                    ? _providers
                    : null;
            }
        }
    }
}
