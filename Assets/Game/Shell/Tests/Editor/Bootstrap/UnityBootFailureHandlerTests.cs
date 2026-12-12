using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.TestTools;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Logging;

namespace Game.Bootstrap.Tests
{
    [TestFixture]
    public sealed class UnityBootFailureHandlerTests
    {
        private GameObject _host;
        private TestGameFlowStep _step;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("BootFailureHandlerTestHost");
            _step = ScriptableObject.CreateInstance<TestGameFlowStep>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_step != null)
            {
                UnityEngine.Object.DestroyImmediate(_step);
            }

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator HandleAsync_WhenTransitionThrows_ShowsTerminalOverlay()
        {
            InvalidOperationException transitionException =
                new InvalidOperationException("transition failure");
            StubTransitionService transitionService = new StubTransitionService(transitionException);
            RecordingLogService logging = new RecordingLogService();
            UnityBootFailureHandler handler = CreateHandler(transitionService, logging);

            yield return handler.HandleAsync(CreateFailure(willRetry: false, willContinue: false))
                .ToCoroutine();

            UnityBootFailureOverlay overlay = _host.GetComponent<UnityBootFailureOverlay>();

            Assert.That(transitionService.CoverCount, Is.EqualTo(1));
            Assert.That(overlay, Is.Not.Null);
            Assert.That(overlay.enabled, Is.True);
            Assert.That(logging.Source, Is.EqualTo("Bootstrap"));
            Assert.That(logging.Levels, Is.EqualTo(new[] { LogLevel.Error }));
            Assert.That(logging.LastException, Is.SameAs(transitionException));
        }

        [Test]
        [Timeout(5000)]
        public async Task HandleAsync_WhenFailureCanContinue_SkipsTerminalOverlay()
        {
            StubTransitionService transitionService = new StubTransitionService();
            RecordingLogService logging = new RecordingLogService();
            UnityBootFailureHandler handler = CreateHandler(transitionService, logging);

            await handler.HandleAsync(CreateFailure(willRetry: true, willContinue: false));

            await handler.HandleAsync(CreateFailure(willRetry: false, willContinue: true));

            Assert.That(transitionService.CoverCount, Is.Zero);
            Assert.That(_host.GetComponent<UnityBootFailureOverlay>(), Is.Null);
            Assert.That(logging.Levels, Is.Empty);
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator HandleAsync_WhenLoggingThrows_UsesUnityFallback()
        {
            InvalidOperationException transitionException =
                new InvalidOperationException("transition failure");
            UnityBootFailureHandler handler = CreateHandler(new StubTransitionService(transitionException), new ThrowingLogService());

            LogAssert.Expect(
                LogType.Exception,
                new Regex("InvalidOperationException: transition failure"));

            yield return handler.HandleAsync(CreateFailure(willRetry: false, willContinue: false))
                .ToCoroutine();

            Assert.That(_host.GetComponent<UnityBootFailureOverlay>(), Is.Not.Null);
        }

        [Test]
        public void Overlay_ShowsTheTerminalMessageWithoutRetry()
        {
            UnityBootFailureOverlay overlay = CreateView().Attach(_host);

            overlay.Show("Unable to start.");

            VisualElement root = overlay.Root;
            Assert.That(root, Is.Not.Null);
            Assert.That(root.Q<Label>("title").text, Is.EqualTo("Startup Error"));
            Assert.That(root.Q<Label>("message").text, Is.EqualTo("Unable to start."));
            Assert.That(root.Q<Button>("retry-button").style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [UnityTest]
        public IEnumerator Overlay_CentersAReadableWindowOnTheScreen()
        {
            UnityBootFailureOverlay overlay = CreateView().Attach(_host);
            overlay.Show("Unable to start.");
            for (int frame = 0; frame < 5; frame++)
            {
                yield return null;
            }

            VisualElement root = overlay.Root;
            Rect window = root.Q<Label>("title").parent.layout;
            Assert.That(root.layout.height, Is.GreaterThan(0f), "The document must fill the screen.");
            Assert.That(window.yMin, Is.GreaterThan(0f));
            Assert.That(window.yMax, Is.LessThan(root.layout.height));
            Assert.That(root.Q<Label>("title").layout.height, Is.GreaterThan(0f), "Text must take up space.");
        }

        [Test]
        public void Overlay_RetryHidesItAndRunsTheRetryOnce()
        {
            UnityBootFailureOverlay overlay = CreateView().Attach(_host);
            int retries = 0;
            overlay.ShowRecoverable("Loading Error", "Try again.", () => retries++);
            Assert.That(overlay.Root.Q<Label>("title").text, Is.EqualTo("Loading Error"));
            Assert.That(overlay.Root.Q<Button>("retry-button").style.display.value, Is.EqualTo(DisplayStyle.Flex));

            overlay.Retry();
            overlay.Retry();

            Assert.That(retries, Is.EqualTo(1));
            Assert.That(overlay.IsVisible, Is.False);
            Assert.That(overlay.Root, Is.Null);
        }

        private static UnityBootFailureView CreateView()
        {
            VisualTreeAsset template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                "Assets/Game/Shell/Bootstrap/Runtime/Presentation/BootFailureOverlay.uxml");
            Assert.That(template, Is.Not.Null);
            return new UnityBootFailureView(template);
        }

        private UnityBootFailureHandler CreateHandler(ITransitionService transitionService, ILogService logging)
        {
            UnityApplicationContext context = new UnityApplicationContext(_host, _host.transform);

            return new UnityBootFailureHandler(context, transitionService, logging, CreateView());
        }

        private GameFlowFailure CreateFailure(bool willRetry, bool willContinue)
        {
            return new GameFlowFailure(
                "Startup",
                _step,
                new InvalidOperationException("startup failure"),
                1,
                willRetry ? 2 : 1,
                willRetry,
                willContinue);
        }

        private sealed class TestGameFlowStep : GameFlowStep
        {
            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }
        }

        private sealed class StubTransitionService : ITransitionService
        {
            private readonly Exception _coverException;

            public int CoverCount { get; private set; }

            public bool IsCovered => false;

            public bool IsTransitioning => false;

            public StubTransitionService(Exception coverException = null)
            {
                _coverException = coverException;
            }

            public UniTask CoverAsync(CancellationToken cancellationToken = default)
            {
                return CoverAsync(0f, cancellationToken);
            }

            public UniTask CoverAsync(float duration, CancellationToken cancellationToken = default)
            {
                CoverCount++;

                if (_coverException != null)
                {
                    throw _coverException;
                }

                return UniTask.CompletedTask;
            }

            public UniTask RevealAsync(CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask RevealAsync(float duration, CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public void SetCoveredImmediate()
            {
            }

            public void SetRevealedImmediate()
            {
            }
        }

        private sealed class RecordingLogService : ILogService
        {
            public List<LogLevel> Levels { get; } =
                new List<LogLevel>();

            public string Source { get; private set; }

            public Exception LastException { get; private set; }

            public ILogService ForSource(string source)
            {
                Source = source;
                return this;
            }

            public bool IsEnabled(LogLevel level)
            {
                return true;
            }

            public void Log(LogLevel level, string message)
            {
                Levels.Add(level);
            }

            public void Log(LogLevel level, string message, Exception exception)
            {
                Levels.Add(level);
                LastException = exception;
            }
        }

        private sealed class ThrowingLogService : ILogService
        {
            public ILogService ForSource(string source)
            {
                return this;
            }

            public bool IsEnabled(LogLevel level)
            {
                return true;
            }

            public void Log(LogLevel level, string message)
            {
                throw new InvalidOperationException("logging failure");
            }

            public void Log(LogLevel level, string message, Exception exception)
            {
                throw new InvalidOperationException("logging failure");
            }
        }
    }
}
