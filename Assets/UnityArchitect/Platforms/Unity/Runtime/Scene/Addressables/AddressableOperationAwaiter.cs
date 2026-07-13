using System;
using System.Threading.Tasks;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace UnityArchitect.Platforms.Unity
{
    internal static class AddressableOperationAwaiter
    {
        public static Task WaitAsync<TObject>(
            AsyncOperationHandle<TObject> handle)
        {
            if (!handle.IsValid())
            {
                return Task.FromException(
                    new InvalidOperationException(
                        "Addressables operation handle is invalid."));
            }

            if (handle.IsDone)
            {
                return Task.CompletedTask;
            }

            TaskCompletionSource<bool> completionSource =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            handle.Completed +=
                _ => completionSource.TrySetResult(true);

            return completionSource.Task;
        }
    }
}