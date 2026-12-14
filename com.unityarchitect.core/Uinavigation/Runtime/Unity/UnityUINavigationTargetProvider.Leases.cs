using System;
using System.Threading;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    internal sealed partial class UnityUINavigationTargetProvider
    {

        private sealed class ResidentLease : IUINavigationScopedTargetLease
        {
            private ResidentTarget _owner;
            private readonly IUINavigationTarget _target;

            public IUINavigationTarget Target => _target;

            public ResidentLease(ResidentTarget owner)
            {
                _owner = owner
                    ?? throw new ArgumentNullException(nameof(owner));
                _target = owner.Target;
            }

            public void EnterScope()
            {
                Volatile.Read(ref _owner)?.EnterScope();
            }

            public void Dispose()
            {
                ResidentTarget owner =
                    Interlocked.Exchange(ref _owner, null);

                owner?.Release();
            }
        }

        private sealed class ResidentTarget : IDisposable
        {
            private readonly object _gate = new object();
            private UnityUINavigationScopeLifecycleBridge _bridge;
            private int _leaseCount;
            private bool _initialized;
            private bool _initial;
            private bool _disposed;

            public UnityUINavigationTarget Target { get; }

            public ResidentTarget(UnityUINavigationTarget target)
            {
                Target = target
                    ?? throw new ArgumentNullException(nameof(target));

                UnityUINavigationScopeLifecycleBridge[] bridges =
                    target.GetComponentsInChildren<
                        UnityUINavigationScopeLifecycleBridge>(true);

                if (bridges.Length > 1)
                {
                    throw new InvalidOperationException(
                        $"Resident UI Navigation target '{target.name}' " +
                        $"contains {bridges.Length} scope lifecycle " +
                        "bridges; at most one is allowed.");
                }

                _bridge = bridges.Length == 1 ? bridges[0] : null;
            }

            public void SetInitialState(bool initial)
            {
                _initial = initial;
            }

            public void Initialize(IServiceProvider serviceProvider)
            {
                lock (_gate)
                {
                    if (_initialized)
                    {
                        return;
                    }

                    if (_disposed)
                    {
                        throw new ObjectDisposedException(
                            nameof(ResidentTarget));
                    }

                    _bridge?.Initialize(serviceProvider);
                    _initialized = true;
                }
            }

            public void InitializeVisualState(int popupBaseSortingOrder)
            {
                Target.InitializeVisualState(
                    _initial,
                    popupBaseSortingOrder);
            }

            public IUINavigationTargetLease Acquire()
            {
                lock (_gate)
                {
                    if (_disposed)
                    {
                        throw new ObjectDisposedException(
                            nameof(ResidentTarget));
                    }

                    if (!_initialized)
                    {
                        throw new InvalidOperationException(
                            $"Resident UI Navigation target " +
                            $"'{Target.name}' has not been initialized.");
                    }

                    _leaseCount++;
                    return new ResidentLease(this);
                }
            }

            // Runs presenter code, so it must not hold the gate.
            public void EnterScope()
            {
                UnityUINavigationScopeLifecycleBridge bridge;

                lock (_gate)
                {
                    bridge = _disposed || _leaseCount == 0 ? null : _bridge;
                }

                bridge?.EnterScope();
            }

            public void Release()
            {
                lock (_gate)
                {
                    if (_disposed || _leaseCount == 0)
                    {
                        return;
                    }

                    _leaseCount--;

                    if (_leaseCount == 0)
                    {
                        _bridge?.ExitScope();
                    }
                }
            }

            public void Dispose()
            {
                UnityUINavigationScopeLifecycleBridge bridge;

                lock (_gate)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    _disposed = true;
                    _leaseCount = 0;
                    bridge = _initialized ? _bridge : null;
                    _bridge = null;
                    _initialized = false;
                }

                bridge?.Dispose();
            }
        }

        private sealed class DynamicLease : IUINavigationScopedTargetLease
        {
            private UnityUINavigationTargetProvider _owner;
            private readonly TargetKey _key;
            private readonly LoadedTarget _loadedTarget;
            private readonly UINavigationLoadPolicy _loadPolicy;

            public IUINavigationTarget Target =>
                _loadedTarget.Target;

            public DynamicLease(
                UnityUINavigationTargetProvider owner,
                TargetKey key,
                LoadedTarget loadedTarget,
                UINavigationLoadPolicy loadPolicy)
            {
                _owner = owner
                    ?? throw new ArgumentNullException(nameof(owner));
                _key = key;
                _loadedTarget = loadedTarget
                    ?? throw new ArgumentNullException(nameof(loadedTarget));
                _loadPolicy = loadPolicy;
            }

            public void EnterScope()
            {
                if (Volatile.Read(ref _owner) != null)
                {
                    _loadedTarget.EnterScope();
                }
            }

            public void Dispose()
            {
                UnityUINavigationTargetProvider owner =
                    Interlocked.Exchange(ref _owner, null);

                owner?.ReleaseDynamicTarget(
                    _key,
                    _loadedTarget,
                    _loadPolicy);
            }
        }

        private sealed class LoadedTarget :
            IDisposable
        {
            private IUnityResourceInstanceHandle _handle;
            private UnityUINavigationScopeLifecycleBridge _bridge;

            public UnityUINavigationTarget Target { get; }

            public LoadedTarget(
                IUnityResourceInstanceHandle handle,
                UnityUINavigationTarget target,
                UnityUINavigationScopeLifecycleBridge bridge)
            {
                _handle = handle
                    ?? throw new ArgumentNullException(nameof(handle));
                Target = target
                    ?? throw new ArgumentNullException(nameof(target));
                _bridge = bridge;
            }

            public void EnterScope()
            {
                _bridge?.EnterScope();
            }

            public void ExitScope()
            {
                _bridge?.ExitScope();
            }

            public void Dispose()
            {
                UnityUINavigationScopeLifecycleBridge bridge =
                    Interlocked.Exchange(ref _bridge, null);
                IUnityResourceInstanceHandle handle =
                    Interlocked.Exchange(ref _handle, null);
                Exception lifecycleException = null;

                try
                {
                    bridge?.Dispose();
                }
                catch (Exception exception)
                {
                    lifecycleException = exception;
                }

                try
                {
                    handle?.Dispose();
                }
                catch (Exception exception)
                {
                    if (lifecycleException == null)
                    {
                        lifecycleException = exception;
                    }
                    else
                    {
                        lifecycleException = new AggregateException(
                            lifecycleException,
                            exception);
                    }
                }

                if (lifecycleException != null)
                {
                    throw lifecycleException;
                }
            }
        }

        private readonly struct TargetKey : IEquatable<TargetKey>
        {
            public UINavigationLayer Layer { get; }
            private readonly string _route;

            public string Route => _route;

            public TargetKey(
                UINavigationLayer layer,
                string route)
            {
                Layer = layer;
                _route = route;
            }

            public bool Equals(TargetKey other)
            {
                return Layer == other.Layer &&
                       string.Equals(
                           _route,
                           other._route,
                           StringComparison.Ordinal);
            }

            public override bool Equals(object value)
            {
                return value is TargetKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((int)Layer * 397) ^
                           StringComparer.Ordinal.GetHashCode(_route);
                }
            }
        }
    }
}
