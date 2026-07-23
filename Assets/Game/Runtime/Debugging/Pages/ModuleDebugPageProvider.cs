using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Core.Modules;

namespace Game.Debugging
{
    internal sealed class ModuleDebugPageProvider : IDebugPageProvider
    {
        private readonly IModuleCatalog _catalog;

        public string Id => "modules";
        public string DisplayName => "Modules";
        public int Order => 3;

        public ModuleDebugPageProvider(IServiceProvider services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _catalog = services.GetRequiredService<IModuleCatalog>();
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Resolved Composition")
                    .Value("Module Count", () => _catalog.Modules.Count.ToString())
                    .Value("Dependency State", ValidateDependencies);

            for (int index = 0; index < _catalog.Modules.Count; index++)
            {
                ModuleRegistration registration = _catalog.Modules[index];
                ModuleRegistration captured = registration;
                builder.Value(
                    $"#{registration.Order + 1:00} {registration.ModuleType.Name}",
                    () => GetDependencySummary(captured));
            }

            return builder.Build();
        }

        private string ValidateDependencies()
        {
            for (int moduleIndex = 0;
                 moduleIndex < _catalog.Modules.Count;
                 moduleIndex++)
            {
                ModuleRegistration module = _catalog.Modules[moduleIndex];

                for (int dependencyIndex = 0;
                     dependencyIndex < module.Dependencies.Count;
                     dependencyIndex++)
                {
                    Type dependency = module.Dependencies[dependencyIndex];
                    if (!_catalog.Contains(dependency))
                    {
                        return $"MISSING · {module.ModuleType.Name} → {dependency.Name}";
                    }
                }
            }

            return "VALID";
        }

        private static string GetDependencySummary(
            ModuleRegistration registration)
        {
            if (registration.Dependencies.Count == 0)
            {
                return "No dependencies";
            }

            string[] names = new string[registration.Dependencies.Count];
            for (int index = 0;
                 index < registration.Dependencies.Count;
                 index++)
            {
                names[index] = registration.Dependencies[index].Name;
            }

            return "Depends on: " + string.Join(", ", names);
        }
    }

}
