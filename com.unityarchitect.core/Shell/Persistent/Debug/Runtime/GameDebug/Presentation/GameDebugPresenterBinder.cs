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

        // Sections come from the popup's scope and the Persistent scope, each with its parents (rewards, data, features
        // installed in the application), plus those the open scenes handed over (level actions). A scope's own list
        // hides its parents', so each side is read across all its scopes.
        internal static IEnumerable<IGameDebugSection> SectionsOf(IServiceProvider services)
        {
            IEnumerable<IGameDebugSection> sections = services.GetServicesFromAllScopes<IGameDebugSection>();
            if (services.GetService(typeof(ISharedServiceProvider)) is ISharedServiceProvider shared)
            {
                sections = sections.Concat(shared.GetServicesFromAllScopes<IGameDebugSection>());
            }

            if (services.GetService(typeof(GameDebugSceneSections)) is GameDebugSceneSections scenes)
            {
                sections = sections.Concat(scenes.Current);
            }

            return sections.Distinct();
        }
    }
}
