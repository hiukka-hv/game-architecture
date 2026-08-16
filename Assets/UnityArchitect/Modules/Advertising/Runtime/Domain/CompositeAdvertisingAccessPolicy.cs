using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class CompositeAdvertisingAccessPolicy :
        IAdvertisingAccessPolicy,
        IAdvertisingOperationAccessPolicy,
        IAdvertisingAccessPolicyChangeSource
    {
        private readonly IAdvertisingAccessPolicy[] _policies;
        private bool _disposed;

        public event Action Changed;

        public CompositeAdvertisingAccessPolicy(
            IReadOnlyList<IAdvertisingAccessPolicy> policies)
        {
            if (policies == null)
            {
                throw new ArgumentNullException(nameof(policies));
            }

            _policies = new IAdvertisingAccessPolicy[policies.Count];

            for (int index = 0; index < policies.Count; index++)
            {
                IAdvertisingAccessPolicy policy = policies[index]
                    ?? throw new ArgumentException(
                        $"Advertising access policy at index {index} is null.",
                        nameof(policies));

                for (int previous = 0; previous < index; previous++)
                {
                    if (ReferenceEquals(_policies[previous], policy))
                    {
                        throw new ArgumentException(
                            "Advertising access policies cannot be registered more than once.",
                            nameof(policies));
                    }
                }

                _policies[index] = policy;

                if (policy is IAdvertisingAccessPolicyChangeSource source)
                {
                    source.Changed += HandlePolicyChanged;
                }
            }
        }

        public AdvertisingAccessDecision Evaluate(
            AdvertisingPlacementDefinition placement)
        {
            return Evaluate(
                new AdvertisingAccessContext(
                    placement,
                    AdvertisingAccessOperation.Present));
        }

        public AdvertisingAccessDecision Evaluate(
            AdvertisingAccessContext context)
        {
            ThrowIfDisposed();

            for (int index = 0; index < _policies.Length; index++)
            {
                IAdvertisingAccessPolicy policy = _policies[index];
                AdvertisingAccessDecision decision =
                    policy is IAdvertisingOperationAccessPolicy operationPolicy
                        ? operationPolicy.Evaluate(context)
                        : policy.Evaluate(context.Placement);

                if (!decision.Allowed)
                {
                    return decision;
                }
            }

            return AdvertisingAccessDecision.Allow();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            for (int index = _policies.Length - 1; index >= 0; index--)
            {
                IAdvertisingAccessPolicy policy = _policies[index];

                if (policy is IAdvertisingAccessPolicyChangeSource source)
                {
                    source.Changed -= HandlePolicyChanged;
                }

                policy.Dispose();
            }

            Changed = null;
        }

        private void HandlePolicyChanged()
        {
            if (!_disposed)
            {
                Changed?.Invoke();
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(CompositeAdvertisingAccessPolicy));
            }
        }
    }
}
