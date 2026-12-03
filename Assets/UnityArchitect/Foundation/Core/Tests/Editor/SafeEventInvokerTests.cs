using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Async;

namespace UnityArchitect.Core.Tests
{
    public sealed class SafeEventInvokerTests
    {
        [Test]
        public void InvokeSafely_NullHandlers_DoesNothing()
        {
            Assert.DoesNotThrow(() => SafeEventInvoker.InvokeSafely<int>(null, 1));
        }

        [Test]
        public void InvokeSafely_FailingObserver_DoesNotStopOthers()
        {
            var calls = new List<string>();
            Action<int> handlers = value => calls.Add("first");
            handlers += value => throw new InvalidOperationException();
            handlers += value => calls.Add("third");

            SafeEventInvoker.InvokeSafely(handlers, 1);

            CollectionAssert.AreEqual(new[] { "first", "third" }, calls);
        }

        [Test]
        public void InvokeSafely_StopsWhenPredicateTurnsTrue()
        {
            var calls = new List<int>();
            bool stopped = false;
            Action<int> handlers = value =>
            {
                calls.Add(1);
                stopped = true;
            };
            handlers += value => calls.Add(2);

            SafeEventInvoker.InvokeSafely(handlers, 0, () => stopped);

            CollectionAssert.AreEqual(new[] { 1 }, calls);
        }

        [Test]
        public void InvokeSafely_WithErrorSink_ReportsEveryFailureAndKeepsGoing()
        {
            var failures = new List<Exception>();
            var calls = new List<int>();
            Action<int> handlers = value => throw new InvalidOperationException("first");
            handlers += value => calls.Add(2);
            handlers += value => throw new ArgumentException("third");

            SafeEventInvoker.InvokeSafely(handlers, 0, null, failures.Add);

            CollectionAssert.AreEqual(new[] { 2 }, calls);
            Assert.That(failures, Has.Count.EqualTo(2));
            Assert.That(failures[0], Is.InstanceOf<InvalidOperationException>());
            Assert.That(failures[1], Is.InstanceOf<ArgumentException>());
        }

        [Test]
        public void InvokeSafely_WithoutSink_UsesDefaultReporter()
        {
            var failures = new List<Exception>();
            Action<Exception> previous = SafeEventInvoker.DefaultErrorReporter;
            SafeEventInvoker.DefaultErrorReporter = failures.Add;

            try
            {
                SafeEventInvoker.InvokeSafely<int>(value => throw new InvalidOperationException(), 1);
            }
            finally
            {
                SafeEventInvoker.DefaultErrorReporter = previous;
            }

            Assert.That(failures, Has.Count.EqualTo(1));
        }

        [Test]
        public void InvokeSafely_Parameterless_ReportsFailureAndKeepsGoing()
        {
            var failures = new List<Exception>();
            int calls = 0;
            Action handlers = () => throw new InvalidOperationException();
            handlers += () => calls++;

            SafeEventInvoker.InvokeSafely(handlers, failures.Add);

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(failures, Has.Count.EqualTo(1));
        }

        [Test]
        public void InvokeSafely_WhenErrorSinkThrows_RemainingObserversStillRun()
        {
            var calls = new List<int>();
            Action<int> handlers = value => throw new InvalidOperationException();
            handlers += value => calls.Add(2);

            Assert.DoesNotThrow(() => SafeEventInvoker.InvokeSafely(
                handlers, 0, null, exception => throw new InvalidOperationException("sink")));

            CollectionAssert.AreEqual(new[] { 2 }, calls);
        }
    }
}
