using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Lifecycle;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.Presentation.Tests
{
    public sealed class UnityUIScopeTests
    {
        private readonly List<string> _events = new List<string>();
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _events.Clear();
            _root = new GameObject("UI Scope");
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_root);
        }

        [Test]
        public void Scope_ImplementsSharedLifecycleParticipantContract()
        {
            UnityUIScope scope = _root.AddComponent<UnityUIScope>();

            Assert.That(scope, Is.AssignableTo<IScopeLifecycleParticipant>());
        }

        [Test]
        public void Initialize_WhenParticipantsExist_DiscoversDeclaredOrder()
        {
            UnityUIScope scope = _root.AddComponent<UnityUIScope>();
            AddParticipant("Late", 20);
            AddParticipant("Early", 10);

            scope.Initialize(new EmptyServiceProvider());
            scope.Enter();

            Assert.That(scope.ParticipantCount, Is.EqualTo(2));
            Assert.That(
                _events,
                Is.EqualTo(
                    new[]
                    {
                        "Early.Initialize",
                        "Late.Initialize",
                        "Early.Enter",
                        "Late.Enter"
                    }));
        }

        [Test]
        public void Initialize_WhenNestedScopeExists_OwnsNearestOnly()
        {
            UnityUIScope outer = _root.AddComponent<UnityUIScope>();
            GameObject nestedObject = new GameObject("Nested UI Scope");
            nestedObject.transform.SetParent(_root.transform);
            UnityUIScope nested = nestedObject.AddComponent<UnityUIScope>();
            AddParticipant("Nested", 10, nestedObject.transform);

            outer.Initialize(new EmptyServiceProvider());
            nested.Initialize(new EmptyServiceProvider());

            Assert.That(outer.ParticipantCount, Is.Zero);
            Assert.That(nested.ParticipantCount, Is.EqualTo(1));
            Assert.That(_events, Is.EqualTo(new[] { "Nested.Initialize" }));
        }

        [Test]
        public void Initialize_WhenParticipantFails_DisposesAttemptedReverse()
        {
            UnityUIScope scope = _root.AddComponent<UnityUIScope>();
            AddParticipant("First", 10);
            RecordingParticipant failing = AddParticipant("Failing", 20);
            failing.ThrowDuringInitialize = true;

            Assert.Throws<InvalidOperationException>(
                () => scope.Initialize(new EmptyServiceProvider()));

            Assert.That(
                _events,
                Is.EqualTo(
                    new[]
                    {
                        "First.Initialize",
                        "Failing.Initialize",
                        "Failing.Dispose",
                        "First.Dispose"
                    }));
            Assert.Throws<ObjectDisposedException>(
                () => scope.Initialize(new EmptyServiceProvider()));
        }

        [Test]
        public void Enter_WhenParticipantFails_RollsBackAttemptedReverse()
        {
            UnityUIScope scope = _root.AddComponent<UnityUIScope>();
            AddParticipant("First", 10);
            RecordingParticipant failing = AddParticipant("Failing", 20);
            failing.ThrowDuringEnter = true;
            scope.Initialize(new EmptyServiceProvider());
            _events.Clear();

            Assert.Throws<InvalidOperationException>(scope.Enter);

            Assert.That(
                _events,
                Is.EqualTo(
                    new[]
                    {
                        "First.Enter",
                        "Failing.Enter",
                        "Failing.Exit",
                        "First.Exit"
                    }));
            Assert.That(scope.IsEntered, Is.False);
        }

        [Test]
        public void Exit_WhenParticipantFails_ExitsRemainingAndAggregatesFailure()
        {
            UnityUIScope scope = _root.AddComponent<UnityUIScope>();
            AddParticipant("First", 10);
            RecordingParticipant failing = AddParticipant("Failing", 20);
            failing.ThrowDuringExit = true;
            scope.Initialize(new EmptyServiceProvider());
            scope.Enter();
            _events.Clear();

            AggregateException failure = Assert.Throws<AggregateException>(scope.Exit);

            Assert.That(failure.InnerExceptions, Has.Count.EqualTo(1));
            Assert.That(_events, Is.EqualTo(new[] { "Failing.Exit", "First.Exit" }));
            Assert.That(scope.IsEntered, Is.False);
        }

        [Test]
        public void Dispose_WhenRepeated_ExitsAndDisposesReverseOnce()
        {
            UnityUIScope scope = _root.AddComponent<UnityUIScope>();
            AddParticipant("First", 10);
            AddParticipant("Second", 20);
            scope.Initialize(new EmptyServiceProvider());
            scope.Enter();
            _events.Clear();

            scope.Dispose();
            scope.Dispose();

            Assert.That(
                _events,
                Is.EqualTo(
                    new[]
                    {
                        "Second.Exit",
                        "First.Exit",
                        "Second.Dispose",
                        "First.Dispose"
                    }));
            Assert.That(scope.IsInitialized, Is.False);
            Assert.That(scope.IsEntered, Is.False);
        }

        private RecordingParticipant AddParticipant(
            string participantName,
            int order,
            Transform parent = null)
        {
            GameObject participantObject = new GameObject(participantName);
            participantObject.transform.SetParent(parent ?? _root.transform);
            RecordingParticipant participant =
                participantObject.AddComponent<RecordingParticipant>();
            participant.Configure(participantName, order, _events);
            return participant;
        }

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object GetService(Type serviceType)
            {
                return null;
            }
        }

        private sealed class RecordingParticipant :
            MonoBehaviour,
            IUiScopeParticipant
        {
            private List<string> _events;
            private string _participantName;

            public int Order { get; private set; }

            public bool ThrowDuringEnter { get; set; }

            public bool ThrowDuringExit { get; set; }

            public bool ThrowDuringInitialize { get; set; }

            public void Configure(
                string participantName,
                int order,
                List<string> events)
            {
                _participantName = participantName;
                Order = order;
                _events = events;
            }

            public void Initialize(IServiceProvider serviceProvider)
            {
                _events.Add($"{_participantName}.Initialize");
                if (ThrowDuringInitialize)
                {
                    throw new InvalidOperationException("Initialize failure.");
                }
            }

            public void Enter()
            {
                _events.Add($"{_participantName}.Enter");
                if (ThrowDuringEnter)
                {
                    throw new InvalidOperationException("Enter failure.");
                }
            }

            public void Exit()
            {
                _events.Add($"{_participantName}.Exit");
                if (ThrowDuringExit)
                {
                    throw new InvalidOperationException("Exit failure.");
                }
            }

            public void Dispose()
            {
                _events.Add($"{_participantName}.Dispose");
            }
        }
    }
}
