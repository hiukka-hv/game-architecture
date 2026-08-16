using System;
using System.Collections.Generic;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    internal sealed class CatalogAdvertisingAccessPolicy :
        IAdvertisingAccessPolicy,
        IAdvertisingOperationAccessPolicy,
        IAdvertisingAccessPolicyChangeSource
    {
        private readonly IAdvertisingAccessPolicy _globalPolicy;
        private readonly Dictionary<string, CompositeAdvertisingAccessPolicy>
            _placementPolicies;
        private bool _disposed;

        public event Action Changed;

        public CatalogAdvertisingAccessPolicy(
            IAdvertisingAccessPolicy globalPolicy,
            IReadOnlyDictionary<string,
                IReadOnlyList<AdvertisingShowConditionRuntime>> conditions)
        {
            _globalPolicy = globalPolicy
                ?? throw new ArgumentNullException(nameof(globalPolicy));
            _placementPolicies =
                new Dictionary<string, CompositeAdvertisingAccessPolicy>(
                    StringComparer.Ordinal);

            if (_globalPolicy is IAdvertisingAccessPolicyChangeSource source)
            {
                source.Changed += HandlePolicyChanged;
            }

            try
            {
                if (conditions == null)
                {
                    return;
                }

                foreach (KeyValuePair<string,
                             IReadOnlyList<AdvertisingShowConditionRuntime>>
                         pair in conditions)
                {
                    if (pair.Value == null || pair.Value.Count == 0)
                    {
                        continue;
                    }

                    var policies =
                        new IAdvertisingAccessPolicy[pair.Value.Count];

                    for (int index = 0; index < pair.Value.Count; index++)
                    {
                        AdvertisingShowConditionRuntime condition =
                            pair.Value[index]
                            ?? throw new ArgumentException(
                                $"Advertising placement '{pair.Key}' has a null runtime condition.",
                                nameof(conditions));
                        policies[index] = new NamedAdvertisingAccessPolicy(
                            condition.DisplayName,
                            condition.Policy);
                    }

                    var composite =
                        new CompositeAdvertisingAccessPolicy(policies);
                    composite.Changed += HandlePolicyChanged;
                    _placementPolicies.Add(pair.Key, composite);
                }
            }
            catch
            {
                Dispose();
                throw;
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
            AdvertisingAccessDecision globalDecision =
                _globalPolicy is IAdvertisingOperationAccessPolicy operation
                    ? operation.Evaluate(context)
                    : _globalPolicy.Evaluate(context.Placement);

            if (!globalDecision.Allowed ||
                context.Operation == AdvertisingAccessOperation.Preload)
            {
                return globalDecision;
            }

            return _placementPolicies.TryGetValue(
                    context.Placement.Id,
                    out CompositeAdvertisingAccessPolicy policy)
                ? policy.Evaluate(context)
                : AdvertisingAccessDecision.Allow();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_globalPolicy is IAdvertisingAccessPolicyChangeSource source)
            {
                source.Changed -= HandlePolicyChanged;
            }

            foreach (CompositeAdvertisingAccessPolicy policy in
                     _placementPolicies.Values)
            {
                policy.Changed -= HandlePolicyChanged;
                policy.Dispose();
            }

            _placementPolicies.Clear();
            _globalPolicy.Dispose();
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
                    nameof(CatalogAdvertisingAccessPolicy));
            }
        }

        internal sealed class AdvertisingShowConditionRuntime
        {
            public string DisplayName { get; }
            public IAdvertisingAccessPolicy Policy { get; }

            public AdvertisingShowConditionRuntime(
                string displayName,
                IAdvertisingAccessPolicy policy)
            {
                DisplayName = string.IsNullOrWhiteSpace(displayName)
                    ? "Show Condition"
                    : displayName.Trim();
                Policy = policy
                    ?? throw new ArgumentNullException(nameof(policy));
            }
        }

        private sealed class NamedAdvertisingAccessPolicy :
            IAdvertisingAccessPolicy,
            IAdvertisingOperationAccessPolicy,
            IAdvertisingAccessPolicyChangeSource
        {
            private readonly string _displayName;
            private readonly IAdvertisingAccessPolicy _inner;

            public event Action Changed;

            public NamedAdvertisingAccessPolicy(
                string displayName,
                IAdvertisingAccessPolicy inner)
            {
                _displayName = displayName;
                _inner = inner;

                if (_inner is IAdvertisingAccessPolicyChangeSource source)
                {
                    source.Changed += HandleChanged;
                }
            }

            public AdvertisingAccessDecision Evaluate(
                AdvertisingPlacementDefinition placement)
            {
                return Prefix(_inner.Evaluate(placement));
            }

            public AdvertisingAccessDecision Evaluate(
                AdvertisingAccessContext context)
            {
                AdvertisingAccessDecision decision =
                    _inner is IAdvertisingOperationAccessPolicy operation
                        ? operation.Evaluate(context)
                        : _inner.Evaluate(context.Placement);
                return Prefix(decision);
            }

            public void Dispose()
            {
                if (_inner is IAdvertisingAccessPolicyChangeSource source)
                {
                    source.Changed -= HandleChanged;
                }

                _inner.Dispose();
                Changed = null;
            }

            private AdvertisingAccessDecision Prefix(
                AdvertisingAccessDecision decision)
            {
                if (decision.Allowed)
                {
                    return decision;
                }

                return AdvertisingAccessDecision.Block(
                    string.IsNullOrWhiteSpace(decision.Reason)
                        ? $"{_displayName} blocked this placement."
                        : $"{_displayName}: {decision.Reason}");
            }

            private void HandleChanged()
            {
                Changed?.Invoke();
            }
        }
    }
}
