using System;
using System.Collections.Generic;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Systems.Localization;

namespace Game.Tests
{
    public sealed class NextLevelLabelPresenterTests
    {
        [Test]
        public void Initialize_FormatsTheNextLevelWithTheLabelKey()
        {
            var view = new View();

            new NextLevelLabelPresenter(view, new Levels { Next = 10 }, new Text()).Initialize();

            Assert.That(view.Shown, Is.EqualTo(new[] { "en:ui.gameplay.level.summary:10" }));
        }

        [Test]
        public void Initialize_BeforeProgressIsOpen_ShowsNothing()
        {
            var view = new View();

            new NextLevelLabelPresenter(view, new Levels { Next = 0 }, new Text()).Initialize();

            Assert.That(view.Shown, Is.EqualTo(new[] { string.Empty }));
        }

        [Test]
        public void LocaleChange_RewritesTheLabelUntilDisposed()
        {
            var view = new View();
            var text = new Text();
            var presenter = new NextLevelLabelPresenter(view, new Levels { Next = 3 }, text);
            presenter.Initialize();

            text.SetLocale("vi");
            presenter.Dispose();
            text.SetLocale("en");

            Assert.That(view.Shown, Is.EqualTo(new[]
            {
                "en:ui.gameplay.level.summary:3", "vi:ui.gameplay.level.summary:3"
            }));
        }

        private sealed class View : INextLevelLabelView
        {
            public string LabelKey => "ui.gameplay.level.summary";

            public List<string> Shown { get; } = new List<string>();

            public void ShowText(string value)
            {
                Shown.Add(value);
            }
        }

        private sealed class Levels : ILevelContinuation
        {
            public int Next { get; set; }

            public int NextLevelNumber => Next;
        }

        private sealed class Text : ILocalizationService
        {
            public string CurrentLocale { get; private set; } = "en";
            public string FallbackLocale => "en";
            public IReadOnlyList<string> AvailableLocales => new[] { "en", "vi" };
            public event Action<string> LocaleChanged;

            public void SetLocale(string locale)
            {
                CurrentLocale = locale;
                LocaleChanged?.Invoke(locale);
            }

            public bool TryGet(string key, out string value)
            {
                value = key;
                return true;
            }

            public string Get(string key, string fallback = null) => key;

            public string Format(string key, params object[] arguments) =>
                CurrentLocale + ":" + key + ":" + string.Join(",", arguments);
        }
    }
}
