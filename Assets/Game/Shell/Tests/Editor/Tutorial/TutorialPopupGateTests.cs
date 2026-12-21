using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Tutorial;
using NUnit.Framework;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Tutorial;
using UnityArchitect.Systems.UINavigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Game.Tests.Tutorial
{
    public sealed class TutorialPopupGateTests
    {
        private const string MenuScenePath = "Assets/Game/Shell/Menu/Scenes/Menu.unity";
        private static readonly TutorialSignal Start = new TutorialSignal("start");

        private Popups _popups;
        private Store _store;
        private float _now;
        private TutorialService _tutorials;
        private TutorialPopupGate _gate;

        [SetUp]
        public void SetUp()
        {
            _popups = new Popups();
            _store = new Store();
            _now = 0f;
            _tutorials = new TutorialService(new TransientTutorialProgressStore());
            _gate = new TutorialPopupGate(_tutorials, _popups, _store, now: () => _now);
            _gate.InitializeAsync().GetAwaiter().GetResult();
        }

        [Test]
        public void NoPopup_ShowsTheStepAtOnce()
        {
            Begin();

            Assert.That(_tutorials.CurrentStep, Is.Not.Null);
        }

        [Test]
        public void OpenAndQueuedPopups_CloseBeforeTheStepShows()
        {
            _popups.Open("offer", "shop");
            _popups.QueuedCount = 1;

            Begin();
            Assert.That(_tutorials.CurrentStep, Is.Null, "the step waits for the popups to close");
            Assert.That(_popups.Routes, Is.Empty);
            Assert.That(_popups.QueuedCount, Is.Zero);

            _tutorials.Tick(0.1);
            Assert.That(_tutorials.CurrentStep, Is.Not.Null);
        }

        [Test]
        public void PopupStillOpening_IsClosedOnceItIsOpen()
        {
            _popups.IsNavigating = true;
            Begin();
            _tutorials.Tick(0.1);
            Assert.That(_tutorials.CurrentStep, Is.Null);

            _popups.IsNavigating = false;
            _popups.Open("offer");
            _tutorials.Tick(0.1);
            _tutorials.Tick(0.1);

            Assert.That(_popups.Routes, Is.Empty);
            Assert.That(_tutorials.CurrentStep, Is.Not.Null);
        }

        [Test]
        public void KeptPopup_StaysOpenAndLosesOnlyWhatIsOverIt()
        {
            _popups.Open("shop", "offer");

            Begin("shop");
            _tutorials.Tick(0.1);

            Assert.That(_popups.Routes, Is.EqualTo(new[] { "shop" }));
            Assert.That(_tutorials.CurrentStep, Is.Not.Null);
        }

        [Test]
        public void PopupThatIsBuying_IsWaitedForAndGetsItsPayment()
        {
            _popups.Open("offer");
            _store.Buying = true;
            Begin();
            _tutorials.Tick(0.1);
            Assert.That(_popups.Routes, Is.EqualTo(new[] { "offer" }));

            _store.Buying = false;
            _tutorials.Tick(0.1);
            Assert.That(_popups.Routes, Is.EqualTo(new[] { "offer" }), "the popup still hears that it was paid");

            _now = 1f;
            _tutorials.Tick(0.1);
            _tutorials.Tick(0.1);
            Assert.That(_popups.Routes, Is.Empty);
            Assert.That(_tutorials.CurrentStep, Is.Not.Null);
        }

        [Test]
        public void PopupOpenedAfterTheStepShows_IsLeftAlone()
        {
            Begin();
            _popups.Open("result");

            _tutorials.Tick(0.1);

            Assert.That(_popups.Routes, Is.EqualTo(new[] { "result" }));
        }

        [Test]
        public void PopupThatCannotClose_DoesNotHoldTheTutorial()
        {
            _popups.Open("offer");
            _popups.FailsToClose = true;

            Begin();
            _tutorials.Tick(0.1);

            Assert.That(_tutorials.CurrentStep, Is.Not.Null);
        }

        [Test]
        public void Shutdown_LeavesTheNextSceneAlone()
        {
            _gate.ShutdownAsync().GetAwaiter().GetResult();
            _popups.Open("offer");

            Begin();

            Assert.That(_tutorials.CurrentStep, Is.Not.Null);
            Assert.That(_popups.Routes, Is.EqualTo(new[] { "offer" }));
        }

        [Test]
        public void MenuScene_ClosesItsPopupsForTutorials()
        {
            UnityScene scene = EditorSceneManager.OpenPreviewScene(MenuScenePath);
            try
            {
                Assert.That(scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<TutorialPopupInstaller>(true)).Count(),
                    Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private void Begin(params string[] keptPopups)
        {
            _tutorials.Register(new TutorialDefinition("intro", new SignalCondition(Start.Name, string.Empty), new[]
            {
                new TutorialStep("0", "text", null, null, TutorialInputPolicy.BlockAll, false, 0.0,
                    new TapAnywhereCondition()),
            }, keptPopups));
            _tutorials.Raise(Start);
        }

        private sealed class Popups : IUIPopupService
        {
            public readonly List<string> Routes = new List<string>();
            public bool FailsToClose;

            public string CurrentRoute => Routes.LastOrDefault();
            public int Depth => Routes.Count;
            public int QueuedCount { get; set; }
            public bool IsNavigating { get; set; }

            public event Action Changed
            {
                add { }
                remove { }
            }

            public void Open(params string[] routes) => Routes.AddRange(routes);

            public Task PresentAsync(UINavigationRequest request,
                UIPopupPresentationMode mode = UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();

            public Task<bool> DismissAsync(CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default)
            {
                Assert.That(route, Is.EqualTo(CurrentRoute));
                Routes.RemoveAt(Routes.Count - 1);
                return Task.FromResult(true);
            }

            public Task DismissAllAsync(bool clearQueue = true, CancellationToken cancellationToken = default)
            {
                if (FailsToClose)
                {
                    return Task.FromException(new InvalidOperationException("stuck"));
                }

                Routes.Clear();
                QueuedCount = clearQueue ? 0 : QueuedCount;
                return Task.CompletedTask;
            }

            public UINavigationSnapshot GetSnapshot() => throw new NotSupportedException();
        }

        private sealed class Store : IIAPService
        {
            public bool Buying;

            public IAPServiceSnapshot Current => new IAPServiceSnapshot(IAPServiceState.Ready, null, true, 0, null,
                Buying ? new[] { "pack" } : null);

            public event Action<IAPServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<IAPPurchaseResult> PurchaseCompleted
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public Task<IAPPurchaseResult> PurchaseAsync(string productId,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();

            public Task<IAPRestoreResult> RestoreAsync(CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public Task RetryPendingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        }
    }
}
