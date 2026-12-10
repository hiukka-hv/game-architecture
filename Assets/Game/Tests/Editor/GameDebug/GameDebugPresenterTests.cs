using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.GameDebug;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests.GameDebug
{
    public sealed class GameDebugPresenterTests
    {
        [Test]
        public void Open_ShowsSectionsInOrder()
        {
            var view = new FakeView();
            var sections = new GameDebugSections(new IGameDebugSection[]
            {
                new Section(20, "Second"), new Section(10, "First"), null,
            });
            Start(view, sections, new Popups());

            Assert.That(view.Pages.ConvertAll(page => page.DisplayName), Is.EqualTo(new[] { "First", "Second" }));
            Assert.That(view.Status, Is.Empty);
        }

        [Test]
        public void Binder_ReadsSectionsFromTheSceneAndEveryParentScope()
        {
            var appSection = new Section(10, "Feature");
            var sceneSection = new Section(20, "Level");
            var appBuilder = new ApplicationBuilder();
            appBuilder.Services.AddSingletonToCollection<IGameDebugSection>(appSection);
            var sceneServices = new ServiceCollection();
            sceneServices.AddSingletonToCollection<IGameDebugSection>(sceneSection);

            using (IApplication app = appBuilder.Build())
            using (IServiceScope scene = sceneServices.BuildScope(app.Services))
            {
                Assert.That(GameDebugPresenterBinder.SectionsOf(scene),
                    Is.EquivalentTo(new IGameDebugSection[] { sceneSection, appSection }),
                    "a feature's section in the application scope shows next to the scene's own");
            }
        }

        [Test]
        public void Button_ReportsDoneOrTheError_AndRefreshes()
        {
            var view = new FakeView();
            Start(view, new GameDebugSections(new IGameDebugSection[] { new Section(0, "Level") }), new Popups());
            int refreshes = view.Refreshes;

            view.Press("Ok");
            Assert.That(view.Status, Is.EqualTo("Done: Ok"));
            Assert.That(view.IsError, Is.False);

            view.Press("Fail");
            Assert.That(view.Status, Does.Contain("Fail failed: broken"));
            Assert.That(view.IsError, Is.True);
            Assert.That(view.Refreshes, Is.GreaterThan(refreshes));
            Assert.That(view.Busy, Is.False);
        }

        [Test]
        public void Close_DismissesThePopup()
        {
            var view = new FakeView();
            var popups = new Popups();
            Start(view, new GameDebugSections(new IGameDebugSection[0]), popups);

            view.Close();

            Assert.That(popups.Dismissed, Is.EqualTo(1));
            Assert.That(view.Status, Does.Contain("No debug sections"));
        }

        [Test]
        public void Launcher_HidesOutsideDebugBuilds_AndOpensTheRoute()
        {
            var hidden = new FakeLauncher();
            var popups = new Popups();
            var off = new GameDebugLauncherPresenter(hidden, false, popups, "debug");
            off.Initialize();
            off.Activate();
            hidden.Click();
            Assert.That(hidden.Visible, Is.False);
            Assert.That(popups.Presented, Is.Empty);

            var shown = new FakeLauncher();
            var on = new GameDebugLauncherPresenter(shown, true, popups, null);
            on.Initialize();
            on.Activate();
            shown.Click();
            Assert.That(shown.Visible, Is.True);
            Assert.That(popups.Presented, Is.EqualTo(new[] { GameDebugLauncherBinder.DefaultRoute }));
        }

        private static void Start(FakeView view, GameDebugSections sections, Popups popups)
        {
            var presenter = new GameDebugPresenter(view, sections, popups, new NoopLog());
            presenter.Initialize();
            presenter.Activate();
        }

        private sealed class Section : IGameDebugSection
        {
            private readonly string _name;

            public Section(int order, string name)
            {
                Order = order;
                _name = name;
            }

            public int Order { get; }

            public DebugPage CreatePage() => new DebugPageBuilder(_name, _name)
                .Button("Ok", _ => Task.CompletedTask)
                .Button("Fail", _ => throw new InvalidOperationException("broken"))
                .Build();
        }

        private sealed class FakeView : IGameDebugView
        {
            public List<DebugPage> Pages { get; private set; } = new List<DebugPage>();
            public string Status { get; private set; }
            public bool IsError { get; private set; }
            public bool Busy { get; private set; }
            public int Refreshes { get; private set; }

            public event Action CloseRequested;
            public event Action<DebugButton> ButtonRequested;
            public event Action<DebugToggle, bool> ToggleRequested;

            public void ShowPages(IReadOnlyList<DebugPage> pages) => Pages = new List<DebugPage>(pages);

            public void RefreshValues() => Refreshes++;

            public void SetStatus(string text, bool isError)
            {
                Status = text;
                IsError = isError;
            }

            public void SetBusy(bool isBusy) => Busy = isBusy;

            public void Close() => CloseRequested?.Invoke();

            public void Press(string label)
            {
                foreach (DebugPage page in Pages)
                {
                    foreach (DebugControl control in page.Controls)
                    {
                        if (control is DebugButton button && button.Label == label)
                        {
                            ButtonRequested?.Invoke(button);
                            return;
                        }
                    }
                }

                ToggleRequested?.Invoke(null, false);
            }
        }

        private sealed class FakeLauncher : IGameDebugLauncherView
        {
            public bool Visible { get; private set; } = true;

            public event Action Clicked;

            public void SetVisible(bool isVisible) => Visible = isVisible;

            public void SetBusy(bool isBusy)
            {
            }

            public void Click() => Clicked?.Invoke();
        }

        private sealed class Popups : IUIPopupService
        {
            public List<string> Presented { get; } = new List<string>();
            public int Dismissed { get; private set; }
            public string CurrentRoute => null;
            public int Depth => 0;
            public int QueuedCount => 0;
            public bool IsNavigating => false;

            public event Action Changed
            {
                add { }
                remove { }
            }

            public Task PresentAsync(UINavigationRequest request,
                UIPopupPresentationMode mode = UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default)
            {
                Presented.Add(request.Route);
                return Task.CompletedTask;
            }

            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default) =>
                DismissAsync(cancellationToken);

            public Task<bool> DismissAsync(CancellationToken cancellationToken = default)
            {
                Dismissed++;
                return Task.FromResult(true);
            }

            public Task DismissAllAsync(bool clearQueue = true, CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

            public UINavigationSnapshot GetSnapshot() => default;
        }

        private sealed class NoopLog : ILogService
        {
            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
            }

            public void Log(LogLevel level, string message, Exception exception)
            {
            }
        }
    }
}
