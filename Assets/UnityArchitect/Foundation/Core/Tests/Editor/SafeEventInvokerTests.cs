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
    }
}
