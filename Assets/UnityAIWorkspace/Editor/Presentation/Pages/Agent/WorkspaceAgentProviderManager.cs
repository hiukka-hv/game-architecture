using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // The Provider chooser displays discoverable registrations, never vendor IDs.
    internal sealed class WorkspaceAgentProviderManager
    {
        private readonly Action<string> openProviderSetup;
        private readonly Func<string, bool> select;
        private readonly Func<bool> canChange;
        private readonly Func<IReadOnlyList<WorkspaceAgentRegistration>> registrations;
        private readonly VisualElement root = new VisualElement();
        private readonly VisualElement list = new VisualElement();
        private readonly Dictionary<string, Button> actions =
            new Dictionary<string, Button>(StringComparer.Ordinal);
        private Label selectedLabel;
        private bool expanded;
        private string listSignature = "";

        internal WorkspaceAgentProviderManager(Action<string> setup,
            Func<string, bool> onSelect, Func<bool> mayChange,
            Func<IReadOnlyList<WorkspaceAgentRegistration>> getRegistrations)
        {
            openProviderSetup = setup ?? throw new ArgumentNullException(nameof(setup));
            select = onSelect ?? throw new ArgumentNullException(nameof(onSelect));
            canChange = mayChange ?? throw new ArgumentNullException(nameof(mayChange));
            registrations = getRegistrations ??
                throw new ArgumentNullException(nameof(getRegistrations));
        }

        internal VisualElement Build()
        {
            root.Clear();
            root.AddToClassList("ua-agent-manager");
            var heading = new VisualElement();
            heading.AddToClassList("ua-agent-manager-heading");
            heading.Add(WorkspaceTaskDashboard.StyledLabel(
                "Available Agents", "ua-agent-provider-title"));
            selectedLabel = WorkspaceTaskDashboard.StyledLabel("", "ua-small");
            heading.Add(selectedLabel);
            heading.Add(WorkspaceTaskDashboard.ActionButton(
                "Show / hide choices", () =>
                {
                    expanded = !expanded;
                    Refresh();
                }));
            root.Add(heading);
            list.AddToClassList("ua-agent-provider-list");
            root.Add(list);
            Refresh();
            return root;
        }

        internal void ShowAgentChoices()
        {
            expanded = true;
            Refresh();
        }

        // Rebuild choices from registrations already loaded by Unity.
        // Newly installed adapters still require script compilation.
        internal void Invalidate()
        {
            listSignature = "";
            Refresh();
        }

        internal void Refresh()
        {
            if (selectedLabel == null) return;
            selectedLabel.text = "Select one AI for the entire Workspace.";
            list.style.display = expanded ? DisplayStyle.Flex : DisplayStyle.None;
            if (!expanded) return;

            var entries = registrations();
            var current = WorkspaceAgentSettings.UiAgentChoice;
            var signature = current + "|" + string.Join("|", entries.Select(x =>
                x.Group + ":" + x.ProviderId + ":" + x.Provider.DisplayName + ":" +
                x.TransportDescription + ":" + x.HasSetup));
            if (signature != listSignature)
            {
                listSignature = signature;
                list.Clear();
                actions.Clear();
                string group = null;
                foreach (var entry in entries)
                {
                    if (!string.Equals(group, entry.Group, StringComparison.Ordinal))
                    {
                        group = entry.Group;
                        list.Add(WorkspaceTaskDashboard.StyledLabel(
                            group.ToUpperInvariant() + " AGENTS", "ua-rail-heading"));
                    }
                    AddAgent(entry);
                }
                list.Add(WorkspaceTaskDashboard.StyledLabel(
                    "One Active Agent serves Chat, Tasks and all Modules. " +
                    "MCP tool-only clients do not become Agent executors. " +
                    "Selecting an Agent never starts a model, MCP listener or Task.",
                    "ua-subtle"));
                WorkspaceTypography.ApplyTree(list);
            }
            foreach (var entry in entries)
            {
                if (actions.TryGetValue(entry.ProviderId, out var button))
                    button.SetEnabled(current != entry.ProviderId && canChange());
            }
        }

        private void AddAgent(WorkspaceAgentRegistration entry)
        {
            var card = new VisualElement();
            card.AddToClassList("ua-agent-provider-item");
            card.style.flexWrap = Wrap.Wrap;
            var info = new VisualElement();
            info.style.flexGrow = 1;
            info.style.minWidth = 0;
            info.Add(WorkspaceTaskDashboard.StyledLabel(
                entry.Provider.DisplayName, "ua-agent-capability-title"));
            info.Add(WorkspaceTaskDashboard.StyledLabel(
                entry.Group + " · " + entry.Summary, "ua-subtle"));
            card.Add(info);
            var id = entry.ProviderId;
            var active = WorkspaceAgentSettings.UiAgentChoice == id;
            var action = WorkspaceTaskDashboard.ActionButton(
                active ? "Selected" : "Use", () =>
                {
                    if (!select(id)) return;
                    listSignature = "";
                    Refresh();
                });
            action.SetEnabled(!active && canChange());
            actions[id] = action;
            card.Add(action);
            if (entry.HasSetup)
                card.Add(WorkspaceTaskDashboard.ActionButton(
                    "Setup", () => openProviderSetup(id)));
            list.Add(card);
        }
    }
}
