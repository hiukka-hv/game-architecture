using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine.UIElements;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    internal sealed class WorkspaceAgentExtensionAttribute : Attribute { }

    internal interface IWorkspaceAgentExtension
    {
        WorkspaceAgentRegistration Register();
    }

    internal sealed class WorkspaceAgentSetupContext
    {
        internal Action<string> Navigate { get; }
        internal Action Close { get; }
        private readonly Func<Type, object> services;

        internal WorkspaceAgentSetupContext(Action<string> navigate, Action close,
            Func<Type, object> serviceResolver)
        {
            Navigate = navigate ?? throw new ArgumentNullException(nameof(navigate));
            Close = close ?? throw new ArgumentNullException(nameof(close));
            services = serviceResolver ?? throw new ArgumentNullException(nameof(serviceResolver));
        }

        internal T Require<T>() where T : class
        {
            var result = services(typeof(T)) as T;
            if (result == null)
                throw new InvalidOperationException(
                    "Required provider setup service is unavailable: " + typeof(T).Name);
            return result;
        }
    }

    internal sealed class WorkspaceAgentSetupContent
    {
        internal VisualElement Root { get; }
        private readonly Action refresh;
        internal WorkspaceAgentSetupContent(VisualElement root, Action refreshAction)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            refresh = refreshAction ?? throw new ArgumentNullException(nameof(refreshAction));
        }
        internal void Refresh() => refresh();
    }

    // All UI metadata and a setup factory live alongside the provider adapter.
    internal sealed class WorkspaceAgentRegistration
    {
        internal IWorkspaceAgentProvider Provider { get; }
        internal string ProviderId => Provider.ProviderId;
        internal string Group { get; }
        internal string TransportDescription { get; }
        internal string Summary { get; }
        internal string SetupTitle { get; }
        internal int Order { get; }
        internal WorkspaceAgentCapabilitySnapshot Capabilities =>
            new WorkspaceAgentCapabilitySnapshot(Provider);
        private readonly Func<WorkspaceAgentSetupContext, WorkspaceAgentSetupContent> factory;
        internal bool HasSetup => factory != null;
        internal WorkspaceAgentRegistration(IWorkspaceAgentProvider provider,
            string group, string transport, string summary, string setupTitle,
            int order, Func<WorkspaceAgentSetupContext, WorkspaceAgentSetupContent> setup)
        {
            Provider = provider ?? throw new ArgumentNullException(nameof(provider));
            if (string.IsNullOrWhiteSpace(provider.ProviderId) ||
                string.IsNullOrWhiteSpace(provider.DisplayName) ||
                string.IsNullOrWhiteSpace(group) || string.IsNullOrWhiteSpace(transport) ||
                string.IsNullOrWhiteSpace(summary) || string.IsNullOrWhiteSpace(setupTitle))
                throw new ArgumentException("Agent registration needs stable ID, name and metadata.");
            Group = group;
            TransportDescription = transport;
            Summary = summary;
            SetupTitle = setupTitle;
            Order = order;
            factory = setup;
        }
        internal WorkspaceAgentSetupContent CreateSetup(WorkspaceAgentSetupContext context)
        {
            if (factory == null)
                throw new InvalidOperationException("No setup registered for Agent: " + ProviderId);
            return factory(context);
        }
    }

    // Only attributed, concrete, parameterless extensions are discovered.
    // Discovery creates no processes, logins or MCP connections.
    internal sealed class WorkspaceAgentPluginRegistry
    {
        private readonly Dictionary<string, WorkspaceAgentRegistration> byId;
        internal IReadOnlyList<WorkspaceAgentRegistration> Registrations { get; }
        internal IReadOnlyList<IWorkspaceAgentProvider> Providers { get; }
        internal WorkspaceAgentProviderRegistry CoreRegistry { get; }

        internal WorkspaceAgentPluginRegistry(IEnumerable<IWorkspaceAgentExtension> extensions)
        {
            if (extensions == null) throw new ArgumentNullException(nameof(extensions));
            var entries = new List<WorkspaceAgentRegistration>();
            foreach (var extension in extensions)
            {
                if (extension == null) throw new ArgumentException("Null Agent extension.");
                var entry = extension.Register();
                if (entry == null) throw new ArgumentException("Null Agent registration.");
                entries.Add(entry);
            }
            entries.Sort((a, b) =>
            {
                return a.Order != b.Order ? a.Order.CompareTo(b.Order) :
                    string.Compare(a.ProviderId, b.ProviderId, StringComparison.Ordinal);
            });
            byId = new Dictionary<string, WorkspaceAgentRegistration>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                if (byId.ContainsKey(entry.ProviderId))
                    throw new ArgumentException("Duplicate Agent ID: " + entry.ProviderId);
                byId.Add(entry.ProviderId, entry);
            }
            Registrations = entries.AsReadOnly();
            Providers = entries.Select(x => x.Provider).ToList().AsReadOnly();
            CoreRegistry = new WorkspaceAgentProviderRegistry(Providers);
        }

        internal bool Contains(string id) =>
            !string.IsNullOrWhiteSpace(id) && byId.ContainsKey(id);
        internal WorkspaceAgentRegistration Resolve(string id)
        {
            if (!Contains(id))
                throw new InvalidOperationException("Unregistered Agent: " + id);
            return byId[id];
        }

        internal static WorkspaceAgentPluginRegistry Discover()
        {
            var items = TypeCache.GetTypesDerivedFrom<IWorkspaceAgentExtension>()
                .Where(t => !t.IsAbstract && !t.IsInterface &&
                    Attribute.IsDefined(t, typeof(WorkspaceAgentExtensionAttribute)))
                .OrderBy(t => t.FullName, StringComparer.Ordinal)
                .Select(t =>
                {
                    if (t.GetConstructor(Type.EmptyTypes) == null)
                        throw new InvalidOperationException(
                            "Agent extension needs a public parameterless constructor: " + t.FullName);
                    return (IWorkspaceAgentExtension)Activator.CreateInstance(t);
                });
            return new WorkspaceAgentPluginRegistry(items);
        }
    }
    // Pure selection policy used by Agent UI and mock regression tests.
    // Rejected selections never commit a change to saved preferences.
    internal static class WorkspaceAgentSelectionPolicy
    {
        internal static bool TrySelect(string id, Func<string, bool> isRegistered,
            Func<bool> mayChange, Action<string> commit)
        {
            if (isRegistered == null) throw new ArgumentNullException(nameof(isRegistered));
            if (mayChange == null) throw new ArgumentNullException(nameof(mayChange));
            if (commit == null) throw new ArgumentNullException(nameof(commit));
            if (string.IsNullOrWhiteSpace(id) || !isRegistered(id) || !mayChange())
                return false;
            commit(id);
            return true;
        }
    }

}
