using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.Platforms.Unity.Transition
{
    public sealed class UnityTransitionModule :
        IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly UnityApplicationContext _context;
        private readonly UnityTransitionView _view;
        private readonly TransitionConfig _config;

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public UnityTransitionModule(
            UnityApplicationContext context,
            UnityTransitionView view,
            TransitionConfig config)
        {
            _context = context
                ?? throw new ArgumentNullException(nameof(context));

            _view = view
                ?? throw new ArgumentNullException(nameof(view));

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

            ValidateViewHierarchy();

            _view.Initialize(
                _config.StartCovered);

            services.AddSingleton(
                _config);

            services.AddSingleton(
                _view);

            services.AddSingleton<
                ITransitionService,
                UnityTransitionService>();
        }

        private void ValidateViewHierarchy()
        {
            bool belongsToApplicationRoot =
                _view.transform == _context.Root ||
                _view.transform.IsChildOf(
                    _context.Root);

            if (!belongsToApplicationRoot)
            {
                throw new InvalidOperationException(
                    $"{nameof(UnityTransitionView)} must belong to the " +
                    "persistent application root hierarchy.");
            }
        }
    }
}