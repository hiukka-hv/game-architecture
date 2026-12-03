using System;

namespace UnityArchitect.Core.Async
{
    /// <summary>
    /// Raises events so that one failing observer cannot stop the others or corrupt the owner's state.
    /// </summary>
    public static class SafeEventInvoker
    {
        /// <summary>
        /// Receives observer failures of owners that pass no error sink. The Unity bootstrap sets it to the console; while it
        /// is null, those failures are swallowed.
        /// </summary>
        public static Action<Exception> DefaultErrorReporter { get; set; }

        /// <summary>
        /// Invokes every handler in <paramref name="handlers"/> in subscription order and reports exceptions thrown by
        /// individual observers to <see cref="DefaultErrorReporter"/>. Does nothing when <paramref name="handlers"/> is null.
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
            InvokeSafely(handlers, value, isStopped, null);
        }

        /// <summary>
        /// Same as <see cref="InvokeSafely{T}(Action{T}, T, Func{bool})"/>, but passes every observer failure to
        /// <paramref name="onError"/> so the owner can log it. A failure inside <paramref name="onError"/> is ignored
        /// and the remaining observers still run.
        /// </summary>
        /// <typeparam name="T">Event payload type.</typeparam>
        /// <param name="handlers">Multicast delegate captured by the caller.</param>
        /// <param name="value">Payload passed to each handler.</param>
        /// <param name="isStopped">Returns true when remaining handlers must be skipped; null never stops.</param>
        /// <param name="onError">Receives each observer exception; null uses the default reporter.</param>
        public static void InvokeSafely<T>(Action<T> handlers, T value, Func<bool> isStopped, Action<Exception> onError)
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
                catch (Exception exception)
                {
                    // Observers must not corrupt the owner of the event.
                    ReportFailure(onError, exception);
                }
            }
        }

        /// <summary>Parameterless form that passes every observer failure to <paramref name="onError"/>.</summary>
        /// <param name="handlers">Multicast delegate captured by the caller; null does nothing.</param>
        /// <param name="onError">Receives each observer exception; null uses the default reporter.</param>
        public static void InvokeSafely(Action handlers, Action<Exception> onError)
        {
            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();
            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action)invocationList[index]).Invoke();
                }
                catch (Exception exception)
                {
                    ReportFailure(onError, exception);
                }
            }
        }

        private static void ReportFailure(Action<Exception> onError, Exception exception)
        {
            Action<Exception> reporter = onError ?? DefaultErrorReporter;
            if (reporter == null)
            {
                return;
            }

            try
            {
                reporter(exception);
            }
            catch
            {
                // A failing error sink must not stop the remaining observers.
            }
        }
    }
}
