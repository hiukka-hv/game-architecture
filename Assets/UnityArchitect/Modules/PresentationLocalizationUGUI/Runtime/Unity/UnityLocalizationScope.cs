using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.Localization
{
    /// <summary>
    /// Renders the localized texts below it and refreshes them when the locale changes.
    /// </summary>
    [AddComponentMenu("Unity Architect/Localization/Localization Scope")]
    [DisallowMultipleComponent]
    public sealed class UnityLocalizationScope :
        MonoBehaviour,
        IUiScopeParticipant
    {
        private readonly HashSet<UnityLocalizedText> _bindings =
            new HashSet<UnityLocalizedText>();

        private ILocalizationService _localization;
        private ILocalizedFontProfileSource _fontProfiles;
        private bool _initialized;
        private bool _entered;
        private bool _disposed;
        private int _mainThreadId;

        public int BindingCount => _bindings.Count;

        public bool IsInitialized => _initialized;

        public int Order => 0;

        public void Initialize(IServiceProvider serviceProvider)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(name);
            }

            if (_initialized)
            {
                return;
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            _localization =
                serviceProvider.GetRequiredService<ILocalizationService>();
            _fontProfiles =
                serviceProvider.GetService(typeof(ILocalizedFontProfileSource)) as ILocalizedFontProfileSource;
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            DiscoverBindings();
            _initialized = true;
        }

        public void Enter()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(name);
            }

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"Localization scope '{name}' must be initialized " +
                    "before entering.");
            }

            EnsureMainThread();

            if (_entered)
            {
                return;
            }

            _localization.LocaleChanged += OnLocaleChanged;
            _entered = true;
            try
            {
                RefreshAll();
            }
            catch
            {
                _entered = false;
                _localization.LocaleChanged -= OnLocaleChanged;
                throw;
            }
        }

        public void Exit()
        {
            if (_disposed || !_entered)
            {
                return;
            }

            _localization.LocaleChanged -= OnLocaleChanged;
            _entered = false;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Exit();
            UnityLocalizedText[] snapshot =
                new UnityLocalizedText[_bindings.Count];
            _bindings.CopyTo(snapshot);
            _bindings.Clear();

            for (int index = 0; index < snapshot.Length; index++)
            {
                snapshot[index]?.Detach(this);
            }

            _localization = null;
            _fontProfiles = null;
            _initialized = false;
            _disposed = true;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        internal void Register(UnityLocalizedText binding)
        {
            if (binding == null || _disposed)
            {
                return;
            }

            binding.Attach(this);
            bool added = _bindings.Add(binding);
            if (added && _entered)
            {
                EnsureMainThread();
                try
                {
                    binding.Render(_localization, _fontProfiles?.Current);
                }
                catch
                {
                    _bindings.Remove(binding);
                    binding.Detach(this);
                    throw;
                }
            }
        }

        internal void Unregister(UnityLocalizedText binding)
        {
            if (binding == null)
            {
                return;
            }

            if (_bindings.Remove(binding))
            {
                binding.Detach(this);
            }
        }

        internal void Refresh(UnityLocalizedText binding)
        {
            if (_entered && binding != null && _bindings.Contains(binding))
            {
                EnsureMainThread();
                binding.Render(_localization, _fontProfiles?.Current);
            }
        }

        private void DiscoverBindings()
        {
            UnityLocalizedText[] discovered =
                GetComponentsInChildren<UnityLocalizedText>(true);
            for (int index = 0; index < discovered.Length; index++)
            {
                UnityLocalizedText binding = discovered[index];
                if (binding != null &&
                    ReferenceEquals(
                        binding.GetComponentInParent<
                            UnityLocalizationScope>(true),
                        this))
                {
                    Register(binding);
                }
            }
        }

        /// <summary>
        /// Renders every binding even when some fail, so one broken key cannot leave the rest of the screen in
        /// the previous language. Failures are rethrown together afterwards.
        /// </summary>
        private void RefreshAll()
        {
            var snapshot = new UnityLocalizedText[_bindings.Count];
            _bindings.CopyTo(snapshot);
            List<Exception> failures = null;

            for (int index = 0; index < snapshot.Length; index++)
            {
                UnityLocalizedText binding = snapshot[index];

                if (binding == null)
                {
                    _bindings.Remove(binding);
                    continue;
                }

                try
                {
                    binding.Render(_localization, _fontProfiles?.Current);
                }
                catch (Exception exception)
                {
                    failures = failures ?? new List<Exception>();
                    failures.Add(exception);
                }
            }

            if (failures == null)
            {
                return;
            }

            if (failures.Count == 1)
            {
                ExceptionDispatchInfo.Capture(failures[0]).Throw();
            }

            throw new AggregateException($"Localization scope '{name}' failed to render {failures.Count} texts.", failures);
        }

        private void OnLocaleChanged(string _)
        {
            EnsureMainThread();
            RefreshAll();
        }

        private void EnsureMainThread()
        {
            if (_initialized &&
                Thread.CurrentThread.ManagedThreadId != _mainThreadId)
            {
                throw new InvalidOperationException(
                    $"Localization scope '{name}' can update Unity UI only " +
                    "on the Unity main thread. Call SetLocale and change " +
                    "localized text arguments on the main thread.");
            }
        }
    }
}
