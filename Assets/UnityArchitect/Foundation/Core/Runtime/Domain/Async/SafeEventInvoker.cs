using System;

namespace UnityArchitect.Core.Async
{
    /// <summary>
    /// Raises events so that one failing observer cannot stop the others or corrupt the owner's state.
    /// </summary>
    public static class SafeEventInvoker
    {
        /// <summary>
        /// Invokes every handler in <paramref name="handlers"/> in subscription order and swallows exceptions thrown by
        /// individual observers. Does nothing when <paramref name="handlers"/> is null.
        /// </summary>
        /// <typeparam name="T">Event payload type.</typeparam>
        /// <param name="handlers">Multicast delegate captured by the caller, usually under its lock.</param>
        /// <param name="value">Payload passed to each handler.</param>
        public static void InvokeSafely<T>(Action<T> handlers, T value)
        {
            InvokeSafely(handlers, value, null);
        }

        /// <summary>
        /// Same as <see cref="InvokeSafely{T}(Action{T}, T)"/>, but checks <paramref name="isStopped"/> before every
        /// handler and stops raising the event as soon as it returns true, for owners that may be disposed while
        /// an observer runs.
        /// </summary>
        /// <typeparam name="T">Event payload type.</typeparam>
        /// <param name="handlers">Multicast delegate captured by the caller.</param>
        /// <param name="value">Payload passed to each handler.</param>
        /// <param name="isStopped">Returns true when remaining handlers must be skipped; null never stops.</param>
        public static void InvokeSafely<T>(Action<T> handlers, T value, Func<bool> isStopped)
        {
            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();
            for (int index = 0; index < invocationList.Length; index++)
            {
                if (isStopped != null && isStopped())
                {
                    return;
                }

                try
                {
                    ((Action<T>)invocationList[index]).Invoke(value);
                }
                catch
                {
                    // Observers must not corrupt the owner of the event.
                }
            }
        }
    }
}
