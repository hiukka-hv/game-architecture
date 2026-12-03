using System;

namespace UnityArchitect.Systems.Pooling
{
    /// <summary>
    /// Creates object pools whose lifecycle callbacks are supplied as delegates.
    /// </summary>
    public interface IObjectPoolFactory
    {
        public const int DefaultMaximumSize = 100;

        /// <summary>Creates a pool.</summary>
        /// <param name="create">
        /// Builds a new item. The pool calls it while holding its internal lock, so it must be quick and must not
        /// block on other threads.
        /// </param>
        IObjectPool<T> Create<T>(
            Func<T> create,
            Action<T> onRent = null,
            Action<T> onReturn = null,
            Action<T> onDestroy = null,
            int initialCapacity = 0,
            int maximumSize = DefaultMaximumSize)
            where T : class;
    }
}
