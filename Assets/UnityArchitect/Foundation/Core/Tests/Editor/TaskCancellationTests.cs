using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Async;

namespace UnityArchitect.Core.Tests
{
    [Timeout(5000)]
    public sealed class TaskCancellationTests
    {
        [Test]
        public async Task WaitForCallerAsync_ReturnsResult_WhenTaskCompletes()
        {
            int result = await TaskCancellation.WaitForCallerAsync(Task.FromResult(7), CancellationToken.None);

            Assert.AreEqual(7, result);
        }

        [Test]
        public void WaitForCallerAsync_Cancelled_ThrowsAndLeavesTaskRunning()
        {
            var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (var cancellation = new CancellationTokenSource())
            {
                Task wait = TaskCancellation.WaitForCallerAsync(source.Task, cancellation.Token);
                cancellation.Cancel();

                // Awaiting a cancelled task rethrows TaskCanceledException, a subclass.
                Assert.CatchAsync<OperationCanceledException>(async () => await wait.ConfigureAwait(false));
                Assert.IsFalse(source.Task.IsCompleted);
            }
        }

        [Test]
        public async Task WaitForCallerAsync_Cancelled_InvokesOnAbandoned()
        {
            var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Task abandoned = null;
            using (var cancellation = new CancellationTokenSource())
            {
                Task wait = TaskCancellation.WaitForCallerAsync(source.Task, cancellation.Token, t => abandoned = t);
                cancellation.Cancel();
                try
                {
                    await wait;
                }
                catch (OperationCanceledException)
                {
                }
            }

            Assert.AreSame(source.Task, abandoned);
        }

        [Test]
        public void WaitForCallerAsync_NullTask_Throws()
        {
            Assert.ThrowsAsync<ArgumentNullException>(
                async () => await TaskCancellation.WaitForCallerAsync(null, CancellationToken.None).ConfigureAwait(false));
        }
    }
}
