using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Pooling;

namespace Game.Debugging
{
    internal sealed class PoolingDebugPageProvider :
        IDebugPageProvider,
        IDisposable
    {
        private readonly DebugServiceAccessor _services;
        private readonly IObjectPool<PoolProbe> _pool;
        private readonly List<PoolProbe> _rented = new List<PoolProbe>();
        private int _createdObjects;
        private int _destroyedObjects;
        private int _rentCallbacks;
        private int _returnCallbacks;
        private bool _disposed;
        private string _ownershipProbe = "Not executed";
        private string _failureProbe = "Not executed";

        public string Id => "pooling";
        public string DisplayName => "Pooling";
        public int Order => 5;

        public PoolingDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
            _pool = _services.Get<IObjectPoolFactory>().Create(
                () => new PoolProbe(++_createdObjects),
                onRent: item => _rentCallbacks++,
                onReturn: item => _returnCallbacks++,
                onDestroy: item => _destroyedObjects++,
                initialCapacity: 2,
                maximumSize: 8);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("State")
                .Value("Created / Destroyed", () => $"{_createdObjects} / {_destroyedObjects}")
                .Value("Rent / Return Callbacks", () => $"{_rentCallbacks} / {_returnCallbacks}")
                .Value("All", () => _pool.CountAll.ToString())
                .Value("Active", () => _pool.CountActive.ToString())
                .Value("Inactive", () => _pool.CountInactive.ToString())
                .Value(
                    "Last Rented Id",
                    () => _rented.Count > 0
                        ? _rented[_rented.Count - 1].Id.ToString()
                        : "None")
                .Header("Capacity")
                .Button("Rent Object", RentObjectAsync)
                .Button("Return Last Object", ReturnObjectAsync)
                .Button("Rent 10 Objects", RentTenAsync)
                .Button("Return All Objects", ReturnAllAsync)
                .Button("Clear Inactive Pool", ClearPoolAsync, true)
                .Header("Safety")
                .Value("Ownership Probe", () => _ownershipProbe)
                .Value("Failure Cleanup Probe", () => _failureProbe)
                .Button("Run Ownership Guards", RunOwnershipProbeAsync)
                .Button("Run Callback Failure Cleanup", RunFailureProbeAsync)
                .Build();
        }

        private Task RentObjectAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            _rented.Add(_pool.Rent());
            return Task.CompletedTask;
        }

        private Task ReturnObjectAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            if (_rented.Count == 0)
            {
                throw new InvalidOperationException("No rented object to return.");
            }

            int lastIndex = _rented.Count - 1;
            PoolProbe item = _rented[lastIndex];
            _rented.RemoveAt(lastIndex);
            _pool.Return(item);
            return Task.CompletedTask;
        }

        private Task ClearPoolAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            _pool.Clear();
            return Task.CompletedTask;
        }

        private Task RentTenAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            for (int index = 0; index < 10; index++)
            {
                _rented.Add(_pool.Rent());
            }

            return Task.CompletedTask;
        }

        private Task ReturnAllAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ReturnAll();
            return Task.CompletedTask;
        }

        private Task RunOwnershipProbeAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            PoolProbe item = _pool.Rent();
            _pool.Return(item);

            bool doubleReturnBlocked = false;
            bool foreignReturnBlocked = false;
            bool duplicateFactoryBlocked = false;

            try
            {
                _pool.Return(item);
            }
            catch (InvalidOperationException)
            {
                doubleReturnBlocked = true;
            }

            try
            {
                _pool.Return(new PoolProbe(-1));
            }
            catch (InvalidOperationException)
            {
                foreignReturnBlocked = true;
            }

            PoolProbe shared = new PoolProbe(-2);
            int duplicateDestroyed = 0;
            IObjectPool<PoolProbe> duplicatePool = null;

            try
            {
                duplicatePool = _services.Get<IObjectPoolFactory>().Create(
                    () => shared,
                    onDestroy: value => duplicateDestroyed++,
                    initialCapacity: 2,
                    maximumSize: 2);
            }
            catch (InvalidOperationException)
            {
                duplicateFactoryBlocked = duplicateDestroyed == 1;
            }
            finally
            {
                duplicatePool?.Dispose();
            }

            _ownershipProbe =
                doubleReturnBlocked &&
                foreignReturnBlocked &&
                duplicateFactoryBlocked
                    ? "Passed · double, foreign, and duplicate blocked"
                    : "Failed";
            return Task.CompletedTask;
        }

        private Task RunFailureProbeAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            int destroyed = 0;
            int reentrantDestroyed = 0;
            bool callbackCleanupPassed = false;
            IObjectPool<PoolProbe> probe =
                _services.Get<IObjectPoolFactory>().Create(
                    () => new PoolProbe(0),
                    onRent: item => throw new InvalidOperationException(
                        "Expected Pooling debug rent failure."),
                    onDestroy: item => destroyed++,
                    maximumSize: 1);

            try
            {
                probe.Rent();
                _failureProbe = "Failed · rent callback did not throw";
            }
            catch (InvalidOperationException)
            {
                callbackCleanupPassed =
                    probe.CountAll == 0 &&
                    destroyed == 1;
                _failureProbe = callbackCleanupPassed
                    ? "Passed · failed rent destroyed exactly once"
                    : $"Failed · all={probe.CountAll}, destroyed={destroyed}";
            }
            finally
            {
                probe.Dispose();
            }

            IObjectPool<PoolProbe> reentrant = null;
            reentrant = _services.Get<IObjectPoolFactory>().Create(
                () => new PoolProbe(1),
                onRent: item => reentrant.Return(item),
                onDestroy: item => reentrantDestroyed++,
                maximumSize: 1);

            bool reentrantBlocked = false;
            try
            {
                reentrant.Rent();
            }
            catch (InvalidOperationException)
            {
                reentrantBlocked =
                    reentrant.CountAll == 0 &&
                    reentrantDestroyed == 1;
            }
            finally
            {
                reentrant.Dispose();
            }

            if (!callbackCleanupPassed || !reentrantBlocked)
            {
                _failureProbe =
                    $"Failed · callback={_failureProbe}, " +
                    $"reentrant={reentrantBlocked}";
            }
            else
            {
                _failureProbe =
                    "Passed · callback failure and reentrant return cleaned";
            }

            return Task.CompletedTask;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ReturnAll();
            _pool.Dispose();
        }

        private void ReturnAll()
        {
            for (int index = _rented.Count - 1; index >= 0; index--)
            {
                _pool.Return(_rented[index]);
            }

            _rented.Clear();
        }

        private sealed class PoolProbe
        {
            public int Id { get; }

            public PoolProbe(int id)
            {
                Id = id;
            }
        }

    }

}
