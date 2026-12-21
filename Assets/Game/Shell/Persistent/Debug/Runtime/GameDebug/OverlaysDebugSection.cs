using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Diagnostics;

namespace Game.GameDebug
{
    /// <summary>
    /// Debug popup section that shows or hides the debug overlays drawn over the game (shortcut buttons, FPS,
    /// on-screen logs) and the gameplay UI the game chose to hide, through <see cref="DebugOverlaySettings"/>, and opens the Diagnostics panel, which stays
    /// reachable here while its FPS launcher is hidden. Rows for an overlay this build lacks are left out.
    /// Main thread only.
    /// </summary>
    internal sealed class OverlaysDebugSection : IGameDebugSection
    {
        private readonly DebugOverlaySettings _overlays;
        private readonly UnityRuntimeDebugHost _diagnostics;

        public OverlaysDebugSection(DebugOverlaySettings overlays, UnityRuntimeDebugHost diagnostics)
        {
            _overlays = overlays;
            _diagnostics = diagnostics;
        }

        public int Order => 1000;

        public DebugPage CreatePage()
        {
            var page = new DebugPageBuilder("overlays", "Overlays");
            if (_overlays != null)
            {
                page.Toggle("Back / Next", Get(DebugOverlay.Shortcuts), Set(DebugOverlay.Shortcuts))
                    .Toggle("FPS", Get(DebugOverlay.Fps), Set(DebugOverlay.Fps))
                    .Toggle("On-screen logs", Get(DebugOverlay.Logs), Set(DebugOverlay.Logs))
                    .Toggle("Game UI", Get(DebugOverlay.GameUi), Set(DebugOverlay.GameUi));
            }

            if (_diagnostics != null)
            {
                page.Button("Open Diagnostics", _ =>
                {
                    _diagnostics.Open();
                    return Task.CompletedTask;
                });
            }

            return page.Build();
        }

        private System.Func<bool> Get(DebugOverlay overlay) => () => _overlays.IsShown(overlay);

        private System.Func<bool, CancellationToken, Task> Set(DebugOverlay overlay) => (shown, _) =>
        {
            _overlays.SetShown(overlay, shown);
            return Task.CompletedTask;
        };
    }
}
