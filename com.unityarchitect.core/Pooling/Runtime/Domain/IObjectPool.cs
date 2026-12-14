using System;

namespace UnityArchitect.Systems.Pooling
{
    /// <summary>
    /// A thread-safe pool of reference-type items. Disposing the pool destroys inactive
    /// items; items returned after disposal are destroyed immediately.
    /// </summary>
    public interface IObjectPool<T> : IDisposable where T : class
    {
        /// <summary>Gets the number of items owned by the pool, active and inactive.</summary>
        int CountAll { get; }

        /// <summary>Gets the number of items waiting in the pool.</summary>
        int CountInactive { get; }

        /// <summary>Gets the number of items currently rented out.</summary>
        int CountActive { get; }

        /// <summary>Takes an inactive item, or creates one when none is available.</summary>
        T Rent();

        /// <summary>
        /// Gives an item back. Throws when the item is not owned by this pool or was already returned.
        /// The item is destroyed instead when the pool already holds its maximum size.
        /// </summary>
        void Return(T item);

        /// <summary>Destroys every inactive item. Active items are unaffected.</summary>
        void Clear();
    }
}
