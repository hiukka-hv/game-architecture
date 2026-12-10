using System;
using System.Collections.Generic;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.GameDebug
{
    public interface IGameDebugView : IPresenterView
    {
        event Action CloseRequested;
        event Action<DebugButton> ButtonRequested;
        event Action<DebugToggle, bool> ToggleRequested;

        /// <summary>Builds one block per page: its title, then a row per control.</summary>
        void ShowPages(IReadOnlyList<DebugPage> pages);

        /// <summary>Reads every value, toggle and field again and hides controls that no longer apply.</summary>
        void RefreshValues();

        void SetStatus(string text, bool isError);

        void SetBusy(bool isBusy);
    }
}
