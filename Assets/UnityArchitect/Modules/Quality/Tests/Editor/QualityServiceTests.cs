using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Quality;

namespace UnityArchitect.Platforms.Unity.Quality.Tests
{
    public sealed class QualityServiceTests
    {
        [Test]
        public void TryApply_WhenIdHasSurroundingWhitespace_ForwardsTrimmedId()
        {
            RecordingProvider provider = new RecordingProvider();

            using (IApplication application = Build(provider))
            {
                QualityApplyResult result = application.Services.GetRequiredService<IQualityService>().TryApply("  High ");

                Assert.That(result, Is.EqualTo(QualityApplyResult.Applied));
                Assert.That(provider.Applied, Is.EqualTo(new[] { "High" }));
            }
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("bad id")]
        public void TryApply_WhenIdIsMalformed_ThrowsWithoutCallingProvider(string presetId)
        {
            RecordingProvider provider = new RecordingProvider();

            using (IApplication application = Build(provider))
            {
                IQualityService service = application.Services.GetRequiredService<IQualityService>();

                Assert.Throws<ArgumentException>(() => service.TryApply(presetId));
                Assert.That(provider.Applied, Is.Empty);
            }
        }

        [Test]
        public void TryApply_WhenProviderReportsFailure_ReturnsProviderResult()
        {
            RecordingProvider provider = new RecordingProvider { Result = QualityApplyResult.Failed };

            using (IApplication application = Build(provider))
            {
                Assert.That(
                    application.Services.GetRequiredService<IQualityService>().TryApply("Low"),
                    Is.EqualTo(QualityApplyResult.Failed));
            }
        }

        [Test]
        public void Properties_WhenRead_ComeFromProvider()
        {
            RecordingProvider provider = new RecordingProvider();

            using (IApplication application = Build(provider))
            {
                IQualityService service = application.Services.GetRequiredService<IQualityService>();

                Assert.That(service.DefaultPresetId, Is.EqualTo("Medium"));
                Assert.That(service.CurrentPresetId, Is.EqualTo("Low"));
                Assert.That(service.Presets, Is.SameAs(provider.Presets));
            }
        }

        [TestCase(0)]
        [TestCase(-2)]
        public void QualityPreset_WhenFrameRateIsInvalid_Throws(int frameRate)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new QualityPreset("High", frameRate));
        }

        private static IApplication Build(IQualityProvider provider)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IQualityProvider>(_ => provider);
            builder.Modules.Add(new QualityModule());
            return builder.Build();
        }

        private sealed class RecordingProvider : IQualityProvider
        {
            public List<string> Applied { get; } = new List<string>();
            public QualityApplyResult Result { get; set; } = QualityApplyResult.Applied;
            public string DefaultPresetId => "Medium";
            public string CurrentPresetId => "Low";
            public IReadOnlyList<QualityPreset> Presets { get; } = new List<QualityPreset>();

            public QualityApplyResult TryApply(string presetId)
            {
                Applied.Add(presetId);
                return Result;
            }
        }
    }
}
