using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Localization.Tests
{
    /// <summary>
    /// Contract of the catalog and lookup extensions: replacing tables at runtime, display names, regional fallback,
    /// missing-key reporting and subscriber failure isolation.
    /// </summary>
    public sealed class LocalizationCatalogTests
    {
        [Test]
        public void AddOrReplaceTable_WhenNewLocale_AddsItWithoutNotifying()
        {
            Harness service = Create("en");
            List<string> changes = new List<string>();
            service.LocaleChanged += changes.Add;

            service.Catalog.AddOrReplaceTable(Table("fr", "greeting", "Bonjour"));
            service.SetLocale("fr");

            Assert.That(service.AvailableLocales, Does.Contain("fr"));
            Assert.That(service.Get("greeting"), Is.EqualTo("Bonjour"));
            Assert.That(changes, Is.EqualTo(new[] { "fr" }));
        }

        [Test]
        public void AddOrReplaceTable_WhenCurrentLocaleReplaced_RaisesLocaleChanged()
        {
            Harness service = Create("en");
            List<string> changes = new List<string>();
            service.LocaleChanged += changes.Add;

            service.Catalog.AddOrReplaceTable(Table("en", "greeting", "Hi"));

            Assert.That(service.Get("greeting"), Is.EqualTo("Hi"));
            Assert.That(changes, Is.EqualTo(new[] { "en" }));
        }

        [Test]
        public void AddOrReplaceTable_WhenOtherLocaleReplaced_DoesNotNotify()
        {
            Harness service = Create("en");
            int count = 0;
            service.LocaleChanged += _ => count++;

            service.Catalog.AddOrReplaceTable(Table("vi", "greeting", "ChÃ o"));

            Assert.That(count, Is.Zero);
        }

        [Test]
        public void AddOrReplaceTable_WhenNull_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => Create("en").Catalog.AddOrReplaceTable(null));
        }

        [Test]
        public void GetDisplayName_UsesTableNameThenCultureNativeNameThenCode()
        {
            Harness service = Create("en");
            service.Catalog.AddOrReplaceTable(new LocalizationTable("fr", Entries("a", "b"), "FranÃ§ais (custom)"));
            service.Catalog.AddOrReplaceTable(Table("zz-unknown-x", "a", "b"));

            Assert.That(service.Catalog.GetDisplayName("fr"), Is.EqualTo("FranÃ§ais (custom)"));
            Assert.That(service.Catalog.GetDisplayName("vi"), Is.Not.Empty.And.Not.EqualTo("vi"));
            Assert.That(service.Catalog.GetDisplayName("zz-unknown-x"), Is.EqualTo("zz-unknown-x"));
            Assert.Throws<ArgumentException>(() => service.Catalog.GetDisplayName("xx"));
        }

        [Test]
        public void Get_WhenRegionalLocaleLacksKey_UsesLanguageLocaleBeforeFallback()
        {
            Harness service = Create("en");
            service.Catalog.AddOrReplaceTable(Table("pt", "greeting", "OlÃ¡"));
            service.Catalog.AddOrReplaceTable(Table("pt-BR", "other", "Outro"));

            service.SetLocale("pt-BR");

            Assert.That(service.Get("greeting"), Is.EqualTo("OlÃ¡"));
            Assert.That(service.Get("other"), Is.EqualTo("Outro"));
        }

        [Test]
        public void MissingKeyObserver_IsToldOncePerKey_AndFailuresDoNotAffectLookup()
        {
            RecordingObserver observer = new RecordingObserver();
            Harness service = Create("en", observer);

            Assert.That(service.Get("nope"), Is.EqualTo("nope"));
            Assert.That(service.Get("nope"), Is.EqualTo("nope"));
            Assert.That(service.Get("greeting"), Is.EqualTo("Hello"));

            Assert.That(observer.Keys, Is.EqualTo(new[] { "nope" }));

            Harness throwing = Create("en", new RecordingObserver { Throw = true });
            Assert.That(throwing.Get("nope"), Is.EqualTo("nope"));
        }

        [Test]
        public void SetLocale_WhenSubscriberThrows_StillChangesAndNotifiesOthers()
        {
            Harness service = Create("en");
            List<string> changes = new List<string>();
            service.LocaleChanged += _ => throw new InvalidOperationException("boom");
            service.LocaleChanged += changes.Add;

            Assert.DoesNotThrow(() => service.SetLocale("vi"));

            Assert.That(service.CurrentLocale, Is.EqualTo("vi"));
            Assert.That(changes, Is.EqualTo(new[] { "vi" }));
        }

        [Test]
        public void LocaleMatcher_PrefersExactThenLanguageThenFallback()
        {
            string[] available = { "en", "pt-PT", "vi" };

            Assert.That(LocalizationLocaleMatcher.Resolve(available, "VI", "en"), Is.EqualTo("vi"));
            Assert.That(LocalizationLocaleMatcher.Resolve(available, "pt-BR", "en"), Is.EqualTo("pt-PT"));
            Assert.That(LocalizationLocaleMatcher.Resolve(available, "ja", "en"), Is.EqualTo("en"));
            Assert.That(LocalizationLocaleMatcher.Resolve(available, null, "en"), Is.EqualTo("en"));
        }

        private static Harness Create(string locale, ILocalizationMissingKeyObserver observer = null)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new ObserverModule(observer));
            builder.Modules.Add(new LocalizationModule(
                new[] { Table("en", "greeting", "Hello"), Table("vi", "greeting", "Xin chào") },
                locale,
                "en"));
            IApplication application = builder.Build();
            return new Harness(
                application.Services.GetRequiredService<ILocalizationService>(),
                application.Services.GetRequiredService<ILocalizationCatalog>());
        }

        private static LocalizationTable Table(string locale, string key, string value)
        {
            return new LocalizationTable(locale, Entries(key, value));
        }

        private static Dictionary<string, string> Entries(string key, string value)
        {
            return new Dictionary<string, string> { [key] = value };
        }

        private sealed class Harness
        {
            private readonly ILocalizationService _service;

            public ILocalizationCatalog Catalog { get; }

            public IReadOnlyList<string> AvailableLocales => _service.AvailableLocales;

            public string CurrentLocale => _service.CurrentLocale;

            public event Action<string> LocaleChanged
            {
                add => _service.LocaleChanged += value;
                remove => _service.LocaleChanged -= value;
            }

            public Harness(ILocalizationService service, ILocalizationCatalog catalog)
            {
                _service = service;
                Catalog = catalog;
            }

            public string Get(string key) => _service.Get(key);

            public void SetLocale(string locale) => _service.SetLocale(locale);
        }

        private sealed class ObserverModule : IModule
        {
            private readonly ILocalizationMissingKeyObserver _observer;

            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public ObserverModule(ILocalizationMissingKeyObserver observer)
            {
                _observer = observer;
            }

            public void ConfigureServices(ServiceCollection services)
            {
                if (_observer != null)
                {
                    services.AddSingleton<ILocalizationMissingKeyObserver>(_observer);
                }
            }
        }

        private sealed class RecordingObserver : ILocalizationMissingKeyObserver
        {
            public List<string> Keys { get; } = new List<string>();

            public bool Throw { get; set; }

            public void KeyMissing(string key, string locale)
            {
                Keys.Add(key);

                if (Throw)
                {
                    throw new InvalidOperationException("observer");
                }
            }
        }
    }
}
