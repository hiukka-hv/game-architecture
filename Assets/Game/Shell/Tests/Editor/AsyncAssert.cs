using System;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Awaited replacements for NUnit's Assert.ThrowsAsync and Assert.CatchAsync. Those block the Unity main
    /// thread until the task ends, so a code path that awaits a main-thread continuation deadlocks the Edit
    /// Mode runner; these await the call instead. Test methods using them must be async.
    /// </summary>
    internal static class AsyncAssert
    {
        /// <summary>Expects exactly <typeparamref name="TException"/>, like Assert.ThrowsAsync.</summary>
        public static async Task<TException> ThrowsAsync<TException>(Func<Task> action)
            where TException : Exception
        {
            Exception thrown = await CaptureAsync(action);
            Assert.That(thrown, Is.TypeOf<TException>());
            return (TException)thrown;
        }

        /// <summary>Expects <typeparamref name="TException"/> or a derived type, like Assert.CatchAsync.</summary>
        public static async Task<TException> CatchAsync<TException>(Func<Task> action)
            where TException : Exception
        {
            Exception thrown = await CaptureAsync(action);
            Assert.That(thrown, Is.InstanceOf<TException>());
            return (TException)thrown;
        }

        private static async Task<Exception> CaptureAsync(Func<Task> action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            try
            {
                await action();
            }
            catch (Exception exception)
            {
                return exception;
            }

            return null;
        }
    }
}
