using System;

namespace UnityArchitect.Systems.Pooling
{
    /// <summary>
    /// Creates object pools whose lifecycle callbacks are supplied as delegates.
    /// </summary>
    public interface IObjectPoolFactory
    {
        public const int DefaultMaximumSize = 100;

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
