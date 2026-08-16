using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Systems.Advertising.Tests
{
    [TestFixture]
    public sealed class AdvertisingConfigurationTests
    {
        private readonly List<UnityEngine.Object> _created =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _created.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(_created[index]);
            }

            _created.Clear();
        }

        [Test]
        public void DisabledConsentDoesNotRequirePrimaryProvider()
        {
            AdvertisingCatalog catalog = CreateCatalog(
                CreateProvider<NoConsentTestProvider>());
            AdvertisingConfiguration configuration =
                CreateConfiguration(catalog, false, null);

            Assert.DoesNotThrow(configuration.Validate);
        }

        [Test]
        public void EnabledConsentRequiresPrimaryProvider()
        {
            AdvertisingCatalog catalog = CreateCatalog(
                CreateProvider<ConsentTestProvider>());
            AdvertisingConfiguration configuration =
                CreateConfiguration(catalog, true, null);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(configuration.Validate);

            StringAssert.Contains(
                "Primary Consent Provider",
                exception.Message);
        }

        [Test]
        public void EnabledConsentAcceptsCatalogProviderWithConsentSupport()
        {
            ConsentTestProvider provider =
                CreateProvider<ConsentTestProvider>();
            AdvertisingCatalog catalog = CreateCatalog(provider);
            AdvertisingConfiguration configuration =
                CreateConfiguration(catalog, true, provider);

            Assert.DoesNotThrow(configuration.Validate);
        }

        private T CreateProvider<T>()
            where T : TestProviderBase
        {
            var placement = Create<AdvertisingPlacementAsset>();
            SetField(placement, "placementKey", "test.banner");
            SetField(placement, "formatKey", "banner");
            SetField(
                placement,
                "behavior",
                AdvertisingBehavior.Display);

            var binding = new UnityAdvertisingProviderBinding();
            SetField(binding, "placement", placement);

            T provider = Create<T>();
            SetField(
                provider,
                "bindings",
                new[] { binding });
            return provider;
        }

        private AdvertisingCatalog CreateCatalog(
            TestProviderBase provider)
        {
            AdvertisingPlacementAsset placement =
                provider.Bindings[0].Placement;
            var catalog = Create<AdvertisingCatalog>();
            SetField(
                catalog,
                "placements",
                new[] { placement });
            SetField(
                catalog,
                "providers",
                new UnityAdvertisingProviderFactoryAsset[] { provider });
            return catalog;
        }

        private AdvertisingConfiguration CreateConfiguration(
            AdvertisingCatalog catalog,
            bool consentEnabled,
            UnityAdvertisingProviderFactoryAsset primary)
        {
            var configuration = Create<AdvertisingConfiguration>();
            SetField(configuration, "catalog", catalog);
            SetField(configuration, "consentEnabled", consentEnabled);
            SetField(configuration, "primaryConsentProvider", primary);
            return configuration;
        }

        private T Create<T>()
            where T : ScriptableObject
        {
            T value = ScriptableObject.CreateInstance<T>();
            _created.Add(value);
            return value;
        }

        private static void SetField(
            object target,
            string fieldName,
            object value)
        {
            Type type = target.GetType();

            while (type != null)
            {
                FieldInfo field = type.GetField(
                    fieldName,
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }

                type = type.BaseType;
            }

            throw new MissingFieldException(
                target.GetType().FullName,
                fieldName);
        }
    }

    internal abstract class TestProviderBase :
        UnityAdvertisingProviderFactoryAsset
    {
        protected override bool RequiresAdUnitId => false;

        public override IAdvertisingGateway CreateGateway(
            IReadOnlyList<AdvertisingPlacementAsset> placements)
        {
            return new RecordingAdvertisingGateway();
        }
    }

    internal sealed class NoConsentTestProvider : TestProviderBase
    {
    }

    internal sealed class ConsentTestProvider : TestProviderBase
    {
        public override bool SupportsAdvertisingConsent => true;

        public override IAdvertisingConsentService CreateConsentService(
            IServiceProvider services)
        {
            return new ControlledAdvertisingConsentService();
        }
    }
}
