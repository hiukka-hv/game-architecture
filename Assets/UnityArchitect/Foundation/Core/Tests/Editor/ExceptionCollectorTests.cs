using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Async;

namespace UnityArchitect.Core.Tests
{
    [TestFixture]
    public sealed class ExceptionCollectorTests
    {
        [Test]
        public void AddException_WhenListIsNull_CreatesListAndKeepsOrder()
        {
            List<Exception> failures = null;
            var first = new InvalidOperationException("first");
            var second = new ArgumentException("second");

            ExceptionCollector.AddException(ref failures, first);
            ExceptionCollector.AddException(ref failures, second);

            Assert.That(failures, Is.EqualTo(new Exception[] { first, second }));
        }

        [Test]
        public void AddException_WhenListExists_AppendsToSameInstance()
        {
            var existing = new List<Exception>();
            List<Exception> failures = existing;

            ExceptionCollector.AddException(ref failures, new InvalidOperationException());

            Assert.That(failures, Is.SameAs(existing));
            Assert.That(existing, Has.Count.EqualTo(1));
        }
    }
}
