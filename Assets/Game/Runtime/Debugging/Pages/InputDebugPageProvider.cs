using System;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Input;

namespace Game.Debugging
{
    internal sealed class InputDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public string Id => "input";
        public string DisplayName => "Input";
        public int Order => 50;

        public InputDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder = new DebugPageBuilder(Id, DisplayName)
                .Header("Input Service")
                .Value("Available", () => (_services.TryGet<IInputService>() != null).ToString())
                .Value("Map Count", () => (_services.TryGet<IInputService>()?.Maps.Count ?? 0).ToString())
                .Button(
                    "Disable All Maps",
                    token =>
                    {
                        _services.Get<IInputService>().DisableAll();
                        return Task.CompletedTask;
                    },
                    true);

            IInputService inputService = _services.TryGet<IInputService>();

            if (inputService != null)
            {
                for (int index = 0; index < inputService.Maps.Count; index++)
                {
                    IInputMap map = inputService.Maps[index];
                    IInputMap capturedMap = map;

                    builder
                        .Header(map.Id)
                        .Toggle(
                            "Enabled",
                            () => capturedMap.IsEnabled,
                            (value, token) =>
                            {
                                if (value) capturedMap.Enable();
                                else capturedMap.Disable();
                                return Task.CompletedTask;
                            })
                        .Value("Actions", () => capturedMap.Actions.Count.ToString());

                    for (int actionIndex = 0;
                         actionIndex < map.Actions.Count;
                         actionIndex++)
                    {
                        IInputAction action =
                            map.Actions[actionIndex];
                        IInputAction capturedAction =
                            action;

                        builder.Value(
                            action.Id,
                            () =>
                                $"{capturedAction.Phase} · " +
                                (capturedAction.IsEnabled
                                    ? "Enabled"
                                    : "Disabled"));
                    }
                }
            }

            return builder.Build();
        }
    }

}
