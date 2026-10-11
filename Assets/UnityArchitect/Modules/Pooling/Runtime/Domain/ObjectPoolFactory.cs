using System;

namespace UnityArchitect.Systems.Pooling
{
    internal sealed class ObjectPoolFactory : IObjectPoolFactory
    {
        public IObjectPool<T> Create<T>(
            Func<T> create,
            Action<T> onRent = null,
            Action<T> onReturn = null,
            Action<T> onDestroy = null,
            int initialCapacity = 0,
            int maximumSize = IObjectPoolFactory.DefaultMaximumSize)
            where T : class
        {
            return new ObjectPool<T>(
                create,
                onRent,
                onReturn,
                onDestroy,
                initialCapacity,
                maximumSize);
        }
    }
}
