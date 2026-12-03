using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Systems.Localization.Tests
{
    /// <summary>
    /// Contract of the engine-independent localization service: fallback lookup,
    /// missing keys, locale switching, culture-aware formatting and construction
    /// validation.
    /// </summary>
    public sealed class LocalizationServiceContractTests
    {
        [Test]
        public void Get_WhenKeyMissingInCurrentLocale_UsesFallbackThenCallerFallbackThenKey()
        {
            ILocalizationService service = Create(defaultLocale: "vi", fallbackLocale: "en");

            Assert.That(service.Get("greeting"), Is.EqualTo("Xin chào"));
            Assert.That(service.Get("only-en"), Is.EqualTo("English only"));
            Assert.That(service.Get("missing", "caller"), Is.EqualTo("caller"));
            Assert.That(service.Get("missing"), Is.EqualTo("missing"));
            Assert.That(service.TryGet("missing", out string value), Is.False);
            Assert.That(value, Is.Null);
        }

        [Test]
        public void Get_WhenKeyHasSurroundingWhitespace_TrimsIt()
        {
            ILocalizationService service = Create(defaultLocale: "en");

            Assert.That(service.Get("  greeting  "), Is.EqualTo("Hello"));
        }

        [Test]
        public void SetLocale_WhenChanged_SwitchesTextAndNotifiesOnce()
        {
            ILocalizationService service = Create(defaultLocale: "en");
            List<string> changes = new List<string>();
            service.LocaleChanged += changes.Add;

            service.SetLocale("VI");
            service.SetLocale("vi");

            Assert.That(service.CurrentLocale, Is.EqualTo("vi"));
            Assert.That(service.Get("greeting"), Is.EqualTo("Xin chào"));
            Assert.That(changes, Is.EqualTo(new[] { "vi" }));
        }

        [Test]
        public void SetLocale_WhenUnknown_RejectsAndKeepsCurrentLocale()
        {
            ILocalizationService service = Create(defaultLocale: "en");

            Assert.Throws<ArgumentException>(() => service.SetLocale("fr"));
            Assert.That(service.CurrentLocale, Is.EqualTo("en"));
        }

        [Test]
        public void Format_UsesTheCurrentLocaleCulture()
        {
            ILocalizationService service = Create(defaultLocale: "en");
            Assert.That(service.Format("price", 1234.5), Is.EqualTo("Price: 1,234.50"));

            service.SetLocale("vi");
            Assert.That(service.Format("price", 1234.5), Is.EqualTo("Giá: 1.234,50"));
        }

        [Test]
        public void Format_WhenValueIsInvalidCompositeFormat_NamesKeyAndLocale()
        {
            ILocalizationService service = Create(defaultLocale: "en");

            FormatException exception =
                Assert.Throws<FormatException>(() => service.Format("broken", 1));

            StringAssert.Contains("'broken'", exception.Message);
            StringAssert.Contains("'en'", exception.Message);
        }

        // Module configuration failures are wrapped by Core with the module name, and the factory registration adds
        // its own wrapper; the root cause is the service's own validation error.
        [Test]
        public void Construct_WhenConfigurationIsInvalid_Rejects()
        {
            AssertRejected<InvalidOperationException>(
                () => Build(Array.Empty<LocalizationTable>(), "en", null));
            AssertRejected<InvalidOperationException>(
                () => Build(new[] { English(), English() }, "en", null));
            AssertRejected<ArgumentException>(
                () => Build(new[] { English() }, "fr", null));
            AssertRejected<ArgumentException>(
                () => Build(new[] { English() }, "en", "fr"));
            Assert.Throws<ArgumentException>(
                () => new LocalizationTable(
                    "en",
                    new Dictionary<string, string> { { "key", "a" }, { " key ", "b" } }));
        }

        private static void AssertRejected<TCause>(TestDelegate build)
            where TCause : Exception
        {
            InvalidOperationException failure =
                Assert.Throws<InvalidOperationException>(build);
            Exception cause = failure.InnerException;

            while (cause is InvalidOperationException && cause.InnerException != null && !(cause is TCause))
            {
                cause = cause.InnerException;
            }

            Assert.That(cause, Is.TypeOf<TCause>());
        }

        [Test]
        public void Get_WhenKeyIsEmpty_Rejects()
        {
            ILocalizationService service = Create(defaultLocale: "en");

            Assert.Throws<ArgumentException>(() => service.Get(" "));
        }

        private static ILocalizationService Create(
            string defaultLocale,
            string fallbackLocale = "en")
        {
            return Build(new[] { English(), Vietnamese() }, defaultLocale, fallbackLocale);
        }

        private static ILocalizationService Build(
            IReadOnlyList<LocalizationTable> tables,
            string defaultLocale,
            string fallbackLocale)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new LocalizationModule(tables, defaultLocale, fallbackLocale));
            IApplication application = builder.Build();
            return application.Services.GetRequiredService<ILocalizationService>();
        }

        private static LocalizationTable English()
        {
            return new LocalizationTable(
                "en",
                new Dictionary<string, string>
                {
                    { "greeting", "Hello" },
                    { "only-en", "English only" },
                    { "price", "Price: {0:N2}" },
                    { "broken", "Value {0" }
                });
        }

        private static LocalizationTable Vietnamese()
        {
            return new LocalizationTable(
                "vi",
                new Dictionary<string, string>
                {
                    { "greeting", "Xin chào" },
                    { "price", "Giá: {0:N2}" }
                });
        }
    }
}
