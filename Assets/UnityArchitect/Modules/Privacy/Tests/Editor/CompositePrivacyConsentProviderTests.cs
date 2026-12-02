using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.Tests
{
    [TestFixture]
    public sealed class CompositePrivacyConsentProviderTests
    {
        private readonly List<ScriptableObject> _assets =
            new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _assets.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(_assets[index]);
            }

            _assets.Clear();
        }

        [Test]
        public void FactoryRejectsMoreThanOneInteractiveProvider()
        {
            PrivacyConsentCatalog catalog = CreateCatalog("ads", "analytics");
            TestPrivacyConsentProviderFactory first = CreateFactory(
                "FirstInteractive",
                PrivacyConsentInteractionMode.Interactive,
                "ads");
            TestPrivacyConsentProviderFactory second = CreateFactory(
                "SecondInteractive",
                PrivacyConsentInteractionMode.Interactive,
                "analytics");
            CompositePrivacyConsentProviderFactoryAsset composite =
                CreateComposite(first, second);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() => composite.Validate(catalog));

            StringAssert.Contains("more than one interactive consent provider", exception.Message);
        }

        [Test]
        public void FactoryAcceptsOneInteractiveAndOnePassiveProvider()
        {
            PrivacyConsentCatalog catalog = CreateCatalog("ads", "analytics");
            TestPrivacyConsentProviderFactory interactive = CreateFactory(
                "Interactive",
                PrivacyConsentInteractionMode.Interactive,
                "ads");
            TestPrivacyConsentProviderFactory passive = CreateFactory(
                "Passive",
                PrivacyConsentInteractionMode.Passive,
                "analytics");
            CompositePrivacyConsentProviderFactoryAsset composite =
                CreateComposite(interactive, passive);

            Assert.DoesNotThrow(() => composite.Validate(catalog));
        }

        [Test]
        public void RuntimeRejectsMoreThanOneInteractiveProvider()
        {
            var first = new RecordingPrivacyConsentProvider();
            var second = new RecordingPrivacyConsentProvider();

            Assert.Throws<ArgumentException>(
                () => new CompositePrivacyConsentProvider(
                    new[]
                    {
                        CreateRegistration(first, "ads", true),
                        CreateRegistration(second, "analytics", true)
                    }));
        }

        [Test]
        public async Task RequestConsentTargetsOnlyInteractiveProvider()
        {
            var interactive = new RecordingPrivacyConsentProvider();
            var passive = new RecordingPrivacyConsentProvider();
            var provider = new CompositePrivacyConsentProvider(
                new[]
                {
                    CreateRegistration(interactive, "ads", true),
                    CreateRegistration(passive, "analytics", false)
                });

            try
            {
                await provider.InitializeAsync(
                    new[]
                    {
                        new PrivacyConsentDefinition("ads"),
                        new PrivacyConsentDefinition("analytics")
                    });
                await provider.RequestConsentAsync();

                Assert.AreEqual(1, interactive.RequestCount);
                Assert.AreEqual(0, passive.RequestCount);
            }
            finally
            {
                provider.Dispose();
            }
        }

        [Test]
        public async Task InitializeAsync_WhenChildrenReportRecords_AggregatesThemInRegistrationOrder()
        {
            var first = new ScriptedPrivacyConsentProvider(Record("ads", PrivacyConsentStatus.Granted));
            var second = new ScriptedPrivacyConsentProvider(Record("analytics", PrivacyConsentStatus.Denied));
            var provider = new CompositePrivacyConsentProvider(
                new[] { CreateRegistration(first, "ads", false), CreateRegistration(second, "analytics", false) });

            try
            {
                await provider.InitializeAsync(new[] { new PrivacyConsentDefinition("ads"), new PrivacyConsentDefinition("analytics") });

                Assert.That(provider.Current.IsInitialized, Is.True);
                Assert.That(provider.Current.IsDegraded, Is.False);
                Assert.That(provider.Current.Records.Select(record => record.PurposeId), Is.EqualTo(new[] { "ads", "analytics" }));
            }
            finally
            {
                provider.Dispose();
            }
        }

        [Test]
        public async Task InitializeAsync_WhenChildReportsUnknownStatus_MarksSnapshotDegraded()
        {
            var child = new ScriptedPrivacyConsentProvider(Record("ads", PrivacyConsentStatus.Unknown));
            var provider = new CompositePrivacyConsentProvider(new[] { CreateRegistration(child, "ads", false) });

            try
            {
                await provider.InitializeAsync(new[] { new PrivacyConsentDefinition("ads") });

                Assert.That(provider.Current.IsDegraded, Is.True);
            }
            finally
            {
                provider.Dispose();
            }
        }

        [Test]
        public void InitializeAsync_WhenChildOmitsOwnedPurpose_Throws()
        {
            var child = new ScriptedPrivacyConsentProvider();
            var provider = new CompositePrivacyConsentProvider(new[] { CreateRegistration(child, "ads", false) });

            try
            {
                Assert.ThrowsAsync<InvalidOperationException>(
                    () => provider.InitializeAsync(new[] { new PrivacyConsentDefinition("ads") }));
            }
            finally
            {
                provider.Dispose();
            }
        }

        [Test]
        public void InitializeAsync_WhenChildReportsPurposeOutsideItsScope_Throws()
        {
            var child = new ScriptedPrivacyConsentProvider(
                Record("ads", PrivacyConsentStatus.Granted),
                Record("analytics", PrivacyConsentStatus.Granted));
            var provider = new CompositePrivacyConsentProvider(new[] { CreateRegistration(child, "ads", false) });

            try
            {
                Assert.ThrowsAsync<InvalidOperationException>(
                    () => provider.InitializeAsync(new[] { new PrivacyConsentDefinition("ads") }));
            }
            finally
            {
                provider.Dispose();
            }
        }

        [Test]
        public void InitializeAsync_WhenChildReportsDuplicatePurpose_Throws()
        {
            var child = new ScriptedPrivacyConsentProvider(
                Record("ads", PrivacyConsentStatus.Granted),
                Record("ads", PrivacyConsentStatus.Denied));
            var provider = new CompositePrivacyConsentProvider(new[] { CreateRegistration(child, "ads", false) });

            try
            {
                Assert.ThrowsAsync<InvalidOperationException>(
                    () => provider.InitializeAsync(new[] { new PrivacyConsentDefinition("ads") }));
            }
            finally
            {
                provider.Dispose();
            }
        }

        private static PrivacyConsentRecord Record(string purposeId, PrivacyConsentStatus status)
        {
            return new PrivacyConsentRecord(purposeId, status, DateTimeOffset.UtcNow);
        }

        private PrivacyConsentCatalog CreateCatalog(params string[] ids)
        {
            PrivacyConsentCatalog catalog = Track(ScriptableObject.CreateInstance<PrivacyConsentCatalog>());
            catalog.name = "TestPrivacyCatalog";
            var serialized = new SerializedObject(catalog);
            SerializedProperty purposes = serialized.FindProperty("purposes");
            purposes.arraySize = ids.Length;

            for (int index = 0; index < ids.Length; index++)
            {
                purposes.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("id")
                    .stringValue = ids[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private TestPrivacyConsentProviderFactory CreateFactory(
            string name,
            PrivacyConsentInteractionMode interactionMode,
            params string[] purposeIds)
        {
            TestPrivacyConsentProviderFactory factory = Track(
                ScriptableObject.CreateInstance<
                    TestPrivacyConsentProviderFactory>());
            factory.name = name;
            factory.Configure(interactionMode, purposeIds);
            return factory;
        }

        private CompositePrivacyConsentProviderFactoryAsset CreateComposite(
            params UnityPrivacyConsentProviderFactoryAsset[] providers)
        {
            CompositePrivacyConsentProviderFactoryAsset composite = Track(
                ScriptableObject.CreateInstance<
                    CompositePrivacyConsentProviderFactoryAsset>());
            composite.name = "TestCompositePrivacyProvider";
            var serialized = new SerializedObject(composite);
            SerializedProperty children = serialized.FindProperty("providers");
            children.arraySize = providers.Length;

            for (int index = 0; index < providers.Length; index++)
            {
                children.GetArrayElementAtIndex(index).objectReferenceValue =
                    providers[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return composite;
        }

        private T Track<T>(T asset) where T : ScriptableObject
        {
            _assets.Add(asset);
            return asset;
        }

        private static CompositePrivacyConsentProviderRegistration
            CreateRegistration(IPrivacyConsentProvider provider, string purposeId, bool canPresentConsentUi)
        {
            return new CompositePrivacyConsentProviderRegistration(
                provider,
                new[] { new PrivacyConsentDefinition(purposeId) },
                canPresentConsentUi);
        }
    }

    internal sealed class TestPrivacyConsentProviderFactory :
        UnityPrivacyConsentProviderFactoryAsset
    {
        private string[] _purposeIds = Array.Empty<string>();
        private PrivacyConsentInteractionMode _interactionMode;

        public override IReadOnlyList<string> PurposeIds => _purposeIds;
        public override PrivacyConsentInteractionMode InteractionMode =>
            _interactionMode;

        public void Configure(PrivacyConsentInteractionMode interactionMode, params string[] purposeIds)
        {
            _interactionMode = interactionMode;
            _purposeIds = purposeIds ?? Array.Empty<string>();
        }

        public override IPrivacyConsentProvider CreateProvider(IServiceProvider services, PrivacyConsentCatalog catalog)
        {
            return new RecordingPrivacyConsentProvider();
        }
    }

    internal sealed class RecordingPrivacyConsentProvider :
        IPrivacyConsentProvider
    {
        private PrivacyConsentProviderSnapshot _current =
            PrivacyConsentProviderSnapshot.Uninitialized();

        public int RequestCount { get; private set; }
        public PrivacyConsentProviderSnapshot Current => _current;

        public event Action<PrivacyConsentProviderSnapshot> Changed;

        public Task InitializeAsync(
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var records = new PrivacyConsentRecord[purposes.Count];

            for (int index = 0; index < purposes.Count; index++)
            {
                records[index] = new PrivacyConsentRecord(
                    purposes[index].Id,
                    PrivacyConsentStatus.NotRequired,
                    DateTimeOffset.UtcNow);
            }

            _current = new PrivacyConsentProviderSnapshot(true, false, records);
            Changed?.Invoke(_current);
            return Task.CompletedTask;
        }

        public Task RefreshAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task RequestConsentAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequestCount++;
            return Task.CompletedTask;
        }

        public Task ShowPrivacyOptionsAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            Changed = null;
        }
    }
    internal sealed class ScriptedPrivacyConsentProvider : IPrivacyConsentProvider
    {
        private readonly PrivacyConsentRecord[] _records;

        public ScriptedPrivacyConsentProvider(params PrivacyConsentRecord[] records)
        {
            _records = records;
        }

        public PrivacyConsentProviderSnapshot Current { get; private set; } =
            PrivacyConsentProviderSnapshot.Uninitialized();

        public event Action<PrivacyConsentProviderSnapshot> Changed;

        public Task InitializeAsync(
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            CancellationToken cancellationToken = default)
        {
            Current = new PrivacyConsentProviderSnapshot(true, false, _records);
            Changed?.Invoke(Current);
            return Task.CompletedTask;
        }

        public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RequestConsentAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ShowPrivacyOptionsAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Dispose()
        {
            Changed = null;
        }
    }
}
