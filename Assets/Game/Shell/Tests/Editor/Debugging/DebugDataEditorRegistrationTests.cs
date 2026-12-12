using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using NUnit.Framework;

namespace Game.Debugging.Tests
{
    public sealed class DebugDataEditorRegistrationTests
    {
        [Test]
        public async Task Initialize_WhenDuplicateKey_RollsBackOnlyOwnedEditors()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor foreign = new RecordingEditor("foreign");
            registry.Register(foreign);
            IDebugDataEditor foreignLease = registry.Find(foreign.Key);
            RecordingEditor first = new RecordingEditor("first");
            DebugDataEditorRegistration registration = new DebugDataEditorRegistration(registry,
                () => new IDebugDataEditor[] { first, new RecordingEditor(foreign.Key) });

            await Game.Tests.AsyncAssert.ThrowsAsync<InvalidOperationException>(() => registration.InitializeAsync().AsTask());
            Assert.That(registry.Find(first.Key), Is.Null);
            Assert.That(registry.Find(foreign.Key), Is.SameAs(foreignLease));
            await registration.ShutdownAsync().AsTask();
            await registry.UnregisterAsync(foreign);
        }

        [Test]
        public async Task Shutdown_WhenReadPending_AllCallersAwaitDrain()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor editor = new RecordingEditor("data");
            DebugDataEditorRegistration registration = new DebugDataEditorRegistration(registry, () => new IDebugDataEditor[] { editor });
            await registration.InitializeAsync().AsTask();
            Task read = registry.Find(editor.Key).ReadAsync(CancellationToken.None);
            Task first = registration.ShutdownAsync().AsTask();
            Task second = registration.ShutdownAsync().AsTask();
            try
            {
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(second.IsCompleted, Is.False);
                Assert.That(registry.Find(editor.Key), Is.Not.Null);
            }
            finally
            {
                editor.Complete();
                await read;
                await Task.WhenAll(first, second);
            }
            Assert.That(registry.Find(editor.Key), Is.Null);
        }

        [Test]
        public async Task Initialize_WhenFirstAttemptFails_AllowsCleanRetry()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor editor = new RecordingEditor("data");
            int attempts = 0;
            DebugDataEditorRegistration registration = new DebugDataEditorRegistration(registry, () =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new InvalidOperationException("factory failed");
                }
                return new IDebugDataEditor[] { editor };
            });
            await Game.Tests.AsyncAssert.ThrowsAsync<InvalidOperationException>(() => registration.InitializeAsync().AsTask());
            await registration.InitializeAsync().AsTask();
            Assert.That(registry.Find(editor.Key), Is.Not.Null);
            await registration.ShutdownAsync().AsTask();
            Assert.That(registry.Keys, Is.Empty);
        }

        [Test]
        public async Task Shutdown_WhenFactoryReenters_RollsBackPartialRegistrationBeforeCompleting()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            RecordingEditor editor = new RecordingEditor("data");
            DebugDataEditorRegistration registration = null;
            Task shutdown = null;
            registration =
                new DebugDataEditorRegistration(registry, () =>
                {
                    shutdown = registration.ShutdownAsync().AsTask();
                    return new IDebugDataEditor[] { editor };
                });
            await Game.Tests.AsyncAssert.ThrowsAsync<InvalidOperationException>(() => registration.InitializeAsync().AsTask());
            Assert.That(shutdown, Is.Not.Null);
            await shutdown;
            Assert.That(registry.Find(editor.Key), Is.Null);
        }

        private sealed class RecordingEditor : IDebugDataEditor
        {
            private readonly TaskCompletionSource<bool> _read = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public RecordingEditor(string key) => Key = key;
            public string Key { get; }
            public DebugDataCapabilities Capabilities => DebugDataCapabilities.ReadOnly;
            public void Complete() => _read.TrySetResult(true);

            public async Task<DebugDataSnapshot> ReadAsync(CancellationToken cancellationToken)
            {
                await _read.Task;
                return new DebugDataSnapshot(this, 0);
            }

            public Task<DebugDataApplyResult> WriteAsync(DebugDataSnapshot baseline, DebugDataSnapshot draft, bool persist,
                CancellationToken cancellationToken) => throw new NotSupportedException();
        }
    }
}
