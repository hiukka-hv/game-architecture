using System;
using NUnit.Framework;

namespace UnityArchitect.Systems.Presentation.Tests
{
    public sealed class AsyncInteractionGateTests
    {
        [Test]
        public void Constructor_WhenCreated_StartsAvailable()
        {
            AsyncInteractionGate gate = new AsyncInteractionGate();

            Assert.That(gate.IsEntered, Is.False);
            Assert.That(gate.IsDisposed, Is.False);
        }

        [Test]
        public void TryEnter_WhenAvailable_AcquiresUntilLeaseIsDisposed()
        {
            AsyncInteractionGate gate = new AsyncInteractionGate();

            bool didEnter = gate.TryEnter(out IDisposable lease);

            Assert.That(didEnter, Is.True);
            Assert.That(lease, Is.Not.Null);
            Assert.That(gate.IsEntered, Is.True);

            lease.Dispose();

            Assert.That(gate.IsEntered, Is.False);
        }

        [Test]
        public void TryEnter_WhenAlreadyEntered_RejectsWithoutLease()
        {
            AsyncInteractionGate gate = new AsyncInteractionGate();
            Assert.That(gate.TryEnter(out IDisposable firstLease), Is.True);

            bool didEnterAgain = gate.TryEnter(out IDisposable rejectedLease);

            Assert.That(didEnterAgain, Is.False);
            Assert.That(rejectedLease, Is.Null);
            Assert.That(gate.IsEntered, Is.True);

            firstLease.Dispose();
        }

        [Test]
        public void LeaseDispose_WhenRepeated_ReleasesExactlyOnce()
        {
            AsyncInteractionGate gate = new AsyncInteractionGate();
            Assert.That(gate.TryEnter(out IDisposable firstLease), Is.True);

            firstLease.Dispose();
            Assert.That(gate.TryEnter(out IDisposable secondLease), Is.True);

            firstLease.Dispose();

            Assert.That(gate.IsEntered, Is.True);
            secondLease.Dispose();
            Assert.That(gate.IsEntered, Is.False);
        }

        [Test]
        public void Dispose_WhenEntered_ReleasesAndRejectsFutureEntries()
        {
            AsyncInteractionGate gate = new AsyncInteractionGate();
            Assert.That(gate.TryEnter(out IDisposable lease), Is.True);

            gate.Dispose();

            Assert.That(gate.IsDisposed, Is.True);
            Assert.That(gate.IsEntered, Is.False);
            Assert.That(gate.TryEnter(out IDisposable rejectedLease), Is.False);
            Assert.That(rejectedLease, Is.Null);
            Assert.DoesNotThrow(lease.Dispose);
        }

        [Test]
        public void Dispose_WhenRepeated_RemainsDisposed()
        {
            AsyncInteractionGate gate = new AsyncInteractionGate();

            gate.Dispose();
            gate.Dispose();

            Assert.That(gate.IsDisposed, Is.True);
            Assert.That(gate.IsEntered, Is.False);
        }
    }
}
