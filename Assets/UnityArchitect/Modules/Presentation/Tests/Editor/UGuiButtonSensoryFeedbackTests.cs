using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiButtonSensoryFeedbackTests
    {
        private Button _button;
        private UGuiButtonSensoryFeedback _component;
        private GameObject _gameObject;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject(
                "ButtonSensoryFeedback",
                typeof(RectTransform),
                typeof(Button));
            _button = _gameObject.GetComponent<Button>();
            _component =
                _gameObject.AddComponent<UGuiButtonSensoryFeedback>();
            Configure(UiSensoryFeedbackCue.Confirm);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void ScopeParticipant_WhenInspected_UsesSensoryFeedbackOrder()
        {
            IUiScopeParticipant participant = _component;

            Assert.That(participant.Order, Is.EqualTo(200));
        }

        [Test]
        public void Initialize_WhenFeedbackMissing_ThrowsActionableError()
        {
            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(
                    () => _component.Initialize(
                        new TestServiceProvider(null)));

            Assert.That(
                exception.Message,
                Does.Contain(typeof(IUiSensoryFeedbackService).FullName));
        }

        [Test]
        public void Initialize_WhenCueIsNone_DoesNotRequireFeedback()
        {
            Configure(UiSensoryFeedbackCue.None);

            _component.Initialize(new TestServiceProvider(null));
            _component.Enter();
            _button.onClick.Invoke();

            Assert.That(_component.Target, Is.SameAs(_button));
            Assert.That(
                _component.ActivationCue,
                Is.EqualTo(UiSensoryFeedbackCue.None));
            Assert.That(_component.IsInitialized, Is.True);
            Assert.That(_component.IsEntered, Is.True);
        }

        [Test]
        public void Enter_WhenNotInitialized_ThrowsActionableError()
        {
            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_component.Enter);

            Assert.That(exception.Message, Does.Contain("initialized"));
        }

        [Test]
        public void Enter_WhenRepeated_AddsOneListener()
        {
            RecordingSensoryFeedbackService feedback =
                new RecordingSensoryFeedbackService();
            _component.Initialize(
                new TestServiceProvider(feedback));

            _component.Enter();
            _component.Enter();
            _button.onClick.Invoke();

            Assert.That(feedback.CallCount, Is.EqualTo(1));
            Assert.That(
                feedback.LastCue,
                Is.EqualTo(UiSensoryFeedbackCue.Confirm));
            Assert.That(_component.IsEntered, Is.True);
        }

        [Test]
        public void Exit_WhenFeedbackPending_CancelsAndRemovesListener()
        {
            RecordingSensoryFeedbackService feedback =
                new RecordingSensoryFeedbackService
                {
                    CompleteSynchronously = false
                };
            _component.Initialize(
                new TestServiceProvider(feedback));
            _component.Enter();
            _button.onClick.Invoke();

            _component.Exit();
            _button.onClick.Invoke();

            Assert.That(feedback.CallCount, Is.EqualTo(1));
            Assert.That(feedback.CancellationObserved, Is.True);
            Assert.That(_component.IsEntered, Is.False);
        }

        [Test]
        public void Dispose_WhenRepeated_RemainsSafeAndRejectsEnter()
        {
            Configure(UiSensoryFeedbackCue.None);
            _component.Initialize(new TestServiceProvider(null));

            _component.Dispose();
            _component.Dispose();

            Assert.That(_component.IsInitialized, Is.False);
            Assert.That(_component.IsEntered, Is.False);
            Assert.Throws<ObjectDisposedException>(_component.Enter);
        }

        [Test]
        public void Click_WhenFeedbackFails_ReportsToLogServiceAndKeepsRunning()
        {
            var log = new RecordingLogService();
            var feedback = new ThrowingSensoryFeedbackService();
            _component.Initialize(new TestServiceProvider(feedback, log));
            _component.Enter();

            _button.onClick.Invoke();

            Assert.That(log.Level, Is.EqualTo(LogLevel.Error));
            Assert.That(log.Failure, Is.SameAs(feedback.Failure));
            Assert.That(_component.IsEntered, Is.True);
        }

        private void Configure(UiSensoryFeedbackCue cue)
        {
            SerializedObject serialized =
                new SerializedObject(_component);
            serialized.FindProperty("target").objectReferenceValue =
                _button;
            serialized.FindProperty("activationCue").enumValueIndex =
                (int)cue;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private sealed class TestServiceProvider : IServiceProvider
        {
            private readonly object[] _services;

            public TestServiceProvider(params object[] services)
            {
                _services = services ?? new object[0];
            }

            public object GetService(Type serviceType)
            {
                for (int index = 0; index < _services.Length; index++)
                {
                    if (serviceType.IsInstanceOfType(_services[index]))
                    {
                        return _services[index];
                    }
                }

                return null;
            }
        }

        private sealed class ThrowingSensoryFeedbackService : IUiSensoryFeedbackService
        {
            public InvalidOperationException Failure { get; } = new InvalidOperationException("feedback failed");

            public Task PlayAsync(UiSensoryFeedbackCue cue, CancellationToken cancellationToken = default)
            {
                return Task.FromException(Failure);
            }
        }

        private sealed class RecordingLogService : ILogService
        {
            public LogLevel Level { get; private set; }

            public Exception Failure { get; private set; }

            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
                Level = level;
            }

            public void Log(LogLevel level, string message, Exception exception)
            {
                Level = level;
                Failure = exception;
            }
        }

        private sealed class RecordingSensoryFeedbackService :
            IUiSensoryFeedbackService
        {
            public bool CancellationObserved { get; private set; }

            public int CallCount { get; private set; }

            public bool CompleteSynchronously { get; set; } = true;

            public UiSensoryFeedbackCue LastCue { get; private set; }

            public Task PlayAsync(
                UiSensoryFeedbackCue cue,
                CancellationToken cancellationToken = default)
            {
                CallCount++;
                LastCue = cue;

                if (CompleteSynchronously)
                {
                    return Task.CompletedTask;
                }

                TaskCompletionSource<bool> pending =
                    new TaskCompletionSource<bool>();
                cancellationToken.Register(
                    () =>
                    {
                        CancellationObserved = true;
                        pending.TrySetCanceled();
                    });
                return pending.Task;
            }
        }
    }
}
