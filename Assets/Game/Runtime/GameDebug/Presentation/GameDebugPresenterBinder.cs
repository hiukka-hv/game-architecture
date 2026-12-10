using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.GameDebug
{
    [DisallowMultipleComponent]
    public sealed class GameDebugPresenterBinder : PresenterBinder
    {
        [SerializeField] private GameDebugView view;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (view == null)
            {
                throw new InvalidOperationException("Debug popup view is not assigned.");
            }

            view.ValidateConfiguration();
            return new GameDebugPresenter(view,
                new GameDebugSections(SectionsOf(serviceProvider)),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetService(typeof(ILogService)) as ILogService);
        }

        // A scene's own list hides the Persistent one, so both are read: app-wide sections (rewards, data) and the
        // scene's (level actions).
        private static IEnumerable<IGameDebugSection> SectionsOf(IServiceProvider services)
        {
            IEnumerable<IGameDebugSection> sections = services.GetServices<IGameDebugSection>();
            if (services.GetService(typeof(ISharedServiceProvider)) is ISharedServiceProvider shared)
            {
                sections = sections.Concat(shared.GetServices<IGameDebugSection>());
            }

            return sections.Distinct();
        }
    }
}
