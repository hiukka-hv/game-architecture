using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Platforms.Unity.Transition
{
    public sealed class UnityTransitionModule :
        IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly Transform _applicationRoot;
        private readonly UnityTransitionVisual _visual;
        private readonly UnityTransitionInputBlocker _inputBlocker;
        private readonly TransitionConfig _config;

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public UnityTransitionModule(
            Transform applicationRoot,
            UnityTransitionVisual visual,
            UnityTransitionInputBlocker inputBlocker,
            TransitionConfig config)
        {
            _applicationRoot = applicationRoot
                ?? throw new ArgumentNullException(
                    nameof(applicationRoot));

            _visual = visual
                ?? throw new ArgumentNullException(nameof(visual));

            _inputBlocker = inputBlocker
                ?? throw new ArgumentNullException(
                    nameof(inputBlocker));

            _config = config
                ?? throw new ArgumentNullException(nameof(config));
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            ValidatePresentationHierarchy();
            _config.Validate();

            services.AddSingleton<ITransitionService>(
                serviceProvider =>
                    new UnityTransitionService(
                        _visual,
                        _inputBlocker,
                        _config));

            services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                TransitionCompositionValidator>();
        }

        private void ValidatePresentationHierarchy()
        {
            _visual.Validate();
            _inputBlocker.Validate();

            bool visualBelongsToApplicationRoot =
                BelongsToApplicationRoot(_visual.transform);

            if (!visualBelongsToApplicationRoot)
            {
                throw new InvalidOperationException(
                    $"{nameof(UnityTransitionVisual)} must belong to the " +
                    "persistent application root hierarchy.");
            }

            bool blockerBelongsToApplicationRoot =
                BelongsToApplicationRoot(_inputBlocker.transform);

            if (!blockerBelongsToApplicationRoot)
            {
                throw new InvalidOperationException(
                    $"{nameof(UnityTransitionInputBlocker)} must belong " +
                    "to the persistent application root hierarchy.");
            }
        }

        private bool BelongsToApplicationRoot(Transform candidate)
        {
            return candidate == _applicationRoot ||
                   candidate.IsChildOf(_applicationRoot);
        }
    }

    internal sealed class TransitionCompositionValidator :
        IApplicationCompositionValidator
    {
        // Resolving the service here creates it during application
        // construction, so the boot cover or reveal state is applied to the
        // transition visual before the first frame of startup.
        public TransitionCompositionValidator(
            ITransitionService transitionService)
        {
            _ = transitionService
                ?? throw new ArgumentNullException(
                    nameof(transitionService));
        }

        public void Validate()
        {
        }
    }
}
