using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Persistent
{
    /// <summary>A point-in-time selection for presentation; it does not grant an authenticated session.</summary>
    internal sealed class GameLoginProviderSelection
    {
        private GameLoginProviderSelection(string hostId, List<Choice> choices)
        {
            HostId = hostId;
            Choices = choices.AsReadOnly();
        }

        internal string HostId { get; }
        internal IReadOnlyList<Choice> Choices { get; }

        // Resolve only on demand; this is not a per-frame poll of SDK state.
        internal static GameLoginProviderSelection Create(GameLoginProviderConfig config,
            GameLoginProviderCatalog catalog, string hostId,
            Func<GameLoginProviderCatalog.Provider, Availability> getAvailability)
        {
            GameLoginProviderCatalog.ValidateId(hostId, "Execution host");
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }
            if (getAvailability == null)
            {
                throw new ArgumentNullException(nameof(getAvailability));
            }
            // Missing optional configuration means no cloud login choices, not an implicit guest SDK sign-in.
            IReadOnlyList<string> ids = config == null ? Array.Empty<string>() : config.CaptureEnabledIds(hostId);
            List<GameLoginProviderCatalog.Provider> providers = new List<GameLoginProviderCatalog.Provider>();
            foreach (string id in ids)
            {
                providers.Add(catalog.GetRequired(id, hostId));
            }
            return Create(providers.AsReadOnly(), hostId, getAvailability);
        }

        internal static GameLoginProviderSelection Create(IReadOnlyList<GameLoginProviderCatalog.Provider> providers,
            string hostId, Func<GameLoginProviderCatalog.Provider, Availability> getAvailability)
        {
            GameLoginProviderCatalog.ValidateId(hostId, "Execution host");
            if (providers == null || getAvailability == null)
            {
                throw new ArgumentNullException(providers == null ? nameof(providers) : nameof(getAvailability));
            }
            GameLoginProviderCatalog catalog = new GameLoginProviderCatalog(providers);
            foreach (GameLoginProviderCatalog.Provider provider in providers)
            {
                catalog.GetRequired(provider.Id, hostId);
            }
            // Validate the complete selected host before consulting any readiness source.
            List<Choice> choices = new List<Choice>();
            foreach (GameLoginProviderCatalog.Provider provider in providers)
            {
                Availability availability = getAvailability(provider);
                if (availability == null)
                {
                    throw new InvalidOperationException(
                        $"Login provider '{provider.Id}' returned no availability for '{hostId}'.");
                }
                choices.Add(new Choice(provider.Id, provider.DisplayName, availability));
            }
            return new GameLoginProviderSelection(hostId, choices);
        }

        internal static string CurrentHostId => ResolveHost(Application.isEditor, Application.platform);

        internal static string ResolveHost(bool isEditor, RuntimePlatform platform)
        {
            if (isEditor)
            {
                return "editor";
            }
            switch (platform)
            {
                case RuntimePlatform.Android:
                    return "android";
                case RuntimePlatform.IPhonePlayer:
                    return "ios";
                case RuntimePlatform.WindowsPlayer:
                    return "windows";
                case RuntimePlatform.OSXPlayer:
                    return "macos";
                case RuntimePlatform.LinuxPlayer:
                    return "linux";
                case RuntimePlatform.WebGLPlayer:
                    return "webgl";
                default:
                    throw new NotSupportedException(
                        $"Execution platform '{platform}' needs an explicit login host mapping.");
            }
        }

        internal enum State
        {
            Ready,
            MissingConfiguration,
            Unavailable
        }

        internal sealed class Availability
        {
            internal Availability(State state, string reason = "")
            {
                if (!Enum.IsDefined(typeof(State), state))
                {
                    throw new ArgumentOutOfRangeException(nameof(state));
                }
                if (state == State.Ready ? !string.IsNullOrEmpty(reason) :
                    string.IsNullOrWhiteSpace(reason) || reason.Length > 256 || reason != reason.Trim())
                {
                    throw new ArgumentException(
                        "Ready providers have no reason; unavailable providers need a bounded, actionable reason.",
                        nameof(reason));
                }
                Status = state;
                Reason = reason ?? string.Empty;
            }

            internal State Status { get; }
            internal string Reason { get; }
        }

        internal sealed class Choice
        {
            internal Choice(string providerId, string displayName, Availability availability)
            {
                ProviderId = providerId;
                DisplayName = displayName;
                Availability = availability;
            }

            internal string ProviderId { get; }
            internal string DisplayName { get; }
            internal Availability Availability { get; }
            internal bool CanSignIn => Availability.Status == State.Ready;
        }
    }
}
