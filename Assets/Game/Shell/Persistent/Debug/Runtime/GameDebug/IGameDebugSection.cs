using UnityArchitect.Core.Diagnostics;

namespace Game.GameDebug
{
    /// <summary>
    /// One part of the game's Debug popup: QA actions on gameplay and player data (play a level, win now, give
    /// rewards…). The shell, each template and each game register their own with
    /// <c>services.AddSingletonToCollection&lt;IGameDebugSection&gt;</c>; the popup lists them by
    /// <see cref="Order"/>. Unlike Diagnostics pages, which inspect the infrastructure, sections change the game.
    /// They exist only while <c>GameRuntimeOptions.IsDebugEnabled</c> (Sandbox builds).
    /// </summary>
    public interface IGameDebugSection
    {
        int Order { get; }

        /// <summary>
        /// The section's controls, built each time the popup opens. Use <see cref="DebugPageBuilder.When"/> to hide
        /// controls that do not apply (for example level actions outside a level).
        /// </summary>
        DebugPage CreatePage();
    }
}
