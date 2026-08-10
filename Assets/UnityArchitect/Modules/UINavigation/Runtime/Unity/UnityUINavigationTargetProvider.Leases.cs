using System;
using System.Threading;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    internal sealed partial class UnityUINavigationTargetProvider
    {

        private sealed class ResidentLease : IUINavigationTargetLease
        {
            public IUINavigationTarget Target { get; }

            public ResidentLease(IUINavigationTarget target)
            {
                Target = target
                    ?? throw new ArgumentNullException(nameof(target));
            }

            public void Dispose()
            {
            }
        }

        private sealed class DynamicLease : IUINavigationTargetLease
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
