using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Resource;

namespace Game.Flow
{
    /// <summary>
    /// The font profile of every localized text. A game's own profile (supplied through its feature set) is used as
    /// is; otherwise the shell's profile is loaded by address at startup, before the first localized text, so no scene
    /// in the build refers to the shell's fonts. Owns the loaded handle until the application shuts down; main thread.
    /// </summary>
    public sealed class GameFontProfile : ILocalizedFontProfileSource, IDisposable
    {
        private readonly string _address;
        private IResourceHandle<LocalizedFontProfile> _handle;

        public GameFontProfile(LocalizedFontProfile supplied, string address)
        {
            Current = supplied;
            _address = address;
            if (supplied == null && string.IsNullOrWhiteSpace(address))
            {
                throw new ArgumentException("A font profile or its address is required.", nameof(address));
            }
        }

        public LocalizedFontProfile Current { get; private set; }

        /// <summary>Loads the shell's profile when no game profile was supplied; does nothing once loaded.</summary>
        public async Task LoadAsync(IResourceService resources, CancellationToken cancellationToken)
        {
            if (resources == null)
            {
                throw new ArgumentNullException(nameof(resources));
            }

            if (Current != null)
            {
                return;
            }

            IResourceHandle<LocalizedFontProfile> handle =
                await resources.LoadAsync<LocalizedFontProfile>(_address, cancellationToken);
            LocalizedFontProfile profile = handle.Value;
            try
            {
                if (profile == null)
                {
                    throw new InvalidOperationException($"Font profile address '{_address}' loaded nothing.");
                }

                profile.ValidateConfiguration();
            }
            catch
            {
                handle.Release();
                throw;
            }

            _handle = handle;
            Current = profile;
        }

        public void Dispose()
        {
            _handle?.Release();
            _handle = null;
        }
    }
}
