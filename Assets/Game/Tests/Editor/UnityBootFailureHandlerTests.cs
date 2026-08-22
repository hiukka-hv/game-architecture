using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;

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

        [Test]
        [Timeout(5000)]
        public async Task HandleAsync_WhenTransitionThrows_ShowsTerminalOverlay()
        {
            InvalidOperationException transitionException =
                new InvalidOperationException("transition failure");
            StubTransitionService transitionService =
                new StubTransitionService(transitionException);
            UnityBootFailureHandler handler = CreateHandler(
                transitionService);

            LogAssert.Expect(
                LogType.Exception,
                new Regex("InvalidOperationException: transition failure"));

            await handler.HandleAsync(
                CreateFailure(
                    willRetry: false,
                    willContinue: false));

            UnityBootFailureOverlay overlay =
                _host.GetComponent<UnityBootFailureOverlay>();

            Assert.That(transitionService.CoverCount, Is.EqualTo(1));
            Assert.That(overlay, Is.Not.Null);
            Assert.That(overlay.enabled, Is.True);
        }

        [Test]
        [Timeout(5000)]
        public async Task HandleAsync_WhenFailureCanContinue_SkipsTerminalOverlay()
        {
            StubTransitionService transitionService =
                new StubTransitionService();
            UnityBootFailureHandler handler = CreateHandler(
                transitionService);

            await handler.HandleAsync(
                CreateFailure(
                    willRetry: true,
                    willContinue: false));

            await handler.HandleAsync(
                CreateFailure(
                    willRetry: false,
                    willContinue: true));

            Assert.That(transitionService.CoverCount, Is.Zero);
            Assert.That(
                _host.GetComponent<UnityBootFailureOverlay>(),
                Is.Null);
        }

        private UnityBootFailureHandler CreateHandler(
            ITransitionService transitionService)
        {
            UnityApplicationContext context =
                new UnityApplicationContext(
                    _host,
                    _host.transform);

            return new UnityBootFailureHandler(
                context,
                transitionService);
        }

        private GameFlowFailure CreateFailure(
            bool willRetry,
            bool willContinue)
        {
            return new GameFlowFailure(
                "Startup",
                _step,
                new InvalidOperationException("startup failure"),
                1,
                1,
                willRetry,
                willContinue);
        }

        private sealed class TestGameFlowStep :
            GameFlowStep
        {
            public override UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }
        }

        private sealed class StubTransitionService :
            ITransitionService
        {
            private readonly Exception _coverException;

            public int CoverCount { get; private set; }

            public bool IsCovered =>
                false;

            public bool IsTransitioning =>
                false;

            public StubTransitionService(
                Exception coverException = null)
            {
                _coverException = coverException;
            }

            public UniTask CoverAsync(
                CancellationToken cancellationToken = default)
            {
                return CoverAsync(
                    0f,
                    cancellationToken);
            }

            public UniTask CoverAsync(
                float duration,
                CancellationToken cancellationToken = default)
            {
                CoverCount++;

                if (_coverException != null)
                {
                    throw _coverException;
                }

                return UniTask.CompletedTask;
            }

            public UniTask RevealAsync(
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask RevealAsync(
                float duration,
                CancellationToken cancellationToken = default)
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
    }
}
