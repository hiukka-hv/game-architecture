using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Debugging;
using NUnit.Framework;

namespace Game.Debugging.Tests
{
    public sealed class DebugDataEditorRegistryTests
    {
        [Test]
        public async Task Unregister_WhenReadIsPending_ReservesKeyUntilReadSettles()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor owner = new RecordingEditor("data");
            registry.Register(owner);
            IDebugDataEditor lease = registry.Find(owner.Key);
            Task<DebugDataSnapshot> read = lease.ReadAsync(CancellationToken.None);
            Task stop = registry.UnregisterAsync(owner);
            try
            {
                Assert.That(stop.IsCompleted, Is.False);
                Assert.That(lease.Capabilities, Is.EqualTo(DebugDataCapabilities.ReadOnly));
                Assert.Throws<InvalidOperationException>(() => registry.Register(new RecordingEditor(owner.Key)));
                await Game.Tests.AsyncAssert.ThrowsAsync<InvalidOperationException>(() => lease.ReadAsync(CancellationToken.None));
            }
            finally
            {
                owner.Complete();
                await read;
                await stop;
            }
            Assert.That(registry.Find(owner.Key), Is.Null);
        }

        [Test]
        public async Task Unregister_WhenCancellationReenters_JoinsExistingDrain()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor owner = new RecordingEditor("data");
            registry.Register(owner);
            Task nested = null;
            owner.OnCanceled = () => nested = registry.UnregisterAsync(owner);
            Task<DebugDataSnapshot> read = registry.Find(owner.Key).ReadAsync(CancellationToken.None);
            Task stop = registry.UnregisterAsync(owner);
            try
            {
                Assert.That(nested, Is.Not.Null);
                Assert.That(nested.IsCompleted, Is.False);
            }
            finally
            {
                owner.Complete();
                await read;
                await stop;
                if (nested != null) await nested;
            }
            Assert.That(registry.Find(owner.Key), Is.Null);
        }

        [Test]
        public async Task Unregister_WhenReadIsQueued_CancelsWithoutCallingOwner()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor owner = new RecordingEditor("data");
            registry.Register(owner);
            IDebugDataEditor lease = registry.Find(owner.Key);
            Task first = lease.ReadAsync(CancellationToken.None);
            Task queued = lease.ReadAsync(CancellationToken.None);
            Task stop = registry.UnregisterAsync(owner);
            try
            {
                try { await queued; Assert.Fail("Queued read must cancel."); }
                catch (OperationCanceledException) { }
                Assert.That(owner.ReadCount, Is.EqualTo(1));
            }
            finally
            {
                owner.Complete();
                await first;
                await stop;
            }
        }

        [Test]
        public async Task Unregister_WhenRepeated_DoesNotRemoveReplacement()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor first = new RecordingEditor("data");
            RecordingEditor next = new RecordingEditor(first.Key);
            registry.Register(first);
            IDebugDataEditor stale = registry.Find(first.Key);
            await registry.UnregisterAsync(first);
            registry.Register(next);
            await registry.UnregisterAsync(first);
            Assert.That(registry.Find(next.Key), Is.Not.SameAs(stale));
            await Game.Tests.AsyncAssert.ThrowsAsync<InvalidOperationException>(() => stale.ReadAsync(CancellationToken.None));
            await registry.UnregisterAsync(next);
        }

        [Test]
        public async Task Keys_WhenRegistryChanges_RemainsSnapshot()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor owner = new RecordingEditor("data");
            registry.Register(owner);
            var keys = registry.Keys;
            await registry.UnregisterAsync(owner);
            Assert.That(keys.ToArray(), Is.EqualTo(new[] { owner.Key }));
            Assert.That(registry.Keys, Is.Empty);
        }

        [Test]
        public async Task Read_WhenCallerAlreadyCanceled_DoesNotInvokeOwner()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor owner = new RecordingEditor("data");
            registry.Register(owner);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                try
                {
                    await registry.Find(owner.Key).ReadAsync(source.Token);
                    Assert.Fail("Canceled read must not run.");
                }
                catch (OperationCanceledException) { }
                Assert.That(owner.ReadCount, Is.Zero);
            }
            await registry.UnregisterAsync(owner);
        }

        private sealed class RecordingEditor : IDebugDataEditor
        {
            private readonly TaskCompletionSource<bool> _read = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public RecordingEditor(string key) => Key = key;
            public string Key { get; }
            public DebugDataCapabilities Capabilities => DebugDataCapabilities.Apply;
            public int ReadCount { get; private set; }
            public Action OnCanceled { get; set; }
            public void Complete() => _read.TrySetResult(true);

            public async Task<DebugDataSnapshot> ReadAsync(CancellationToken cancellationToken)
            {
                ReadCount++;
                using (cancellationToken.Register(() => OnCanceled?.Invoke()))
                {
                    await _read.Task;
                    return new DebugDataSnapshot(this, 0);
                }
            }

            public Task<DebugDataApplyResult> WriteAsync(DebugDataSnapshot baseline, DebugDataSnapshot draft, bool persist,
                CancellationToken cancellationToken) => throw new NotSupportedException();
        }
    }
}
