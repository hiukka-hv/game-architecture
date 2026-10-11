using System;

namespace UnityArchitect.Systems.Pooling
{
    public interface IObjectPool<T> : IDisposable where T : class
    {
        int CountAll { get; }

        int CountInactive { get; }

        int CountActive { get; }

        T Rent();

        void Return(T item);

        void Clear();
    }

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
