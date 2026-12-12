using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.GameDebug
{
    /// <summary>
    /// Shows the debug sections of the current scope and runs their actions one at a time. A failed action is
    /// reported in the popup and logged; it never closes the popup.
    /// </summary>
    public sealed class GameDebugPresenter : Presenter<IGameDebugView>
    {
        private readonly GameDebugSections _sections;
        private readonly IUIPopupService _popups;
        private readonly ILogService _log;
        private bool _busy;

        public GameDebugPresenter(IGameDebugView view, GameDebugSections sections, IUIPopupService popups,
            ILogService log)
            : base(view)
        {
            _sections = sections ?? throw new ArgumentNullException(nameof(sections));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _log = log;
        }

        protected override void OnActivate()
        {
            View.CloseRequested += OnCloseRequested;
            View.ButtonRequested += OnButtonRequested;
            View.ToggleRequested += OnToggleRequested;
            View.ChoiceRequested += OnChoiceRequested;
            _ = OpenAsync();
        }

        protected override void OnDeactivate()
        {
            View.CloseRequested -= OnCloseRequested;
            View.ButtonRequested -= OnButtonRequested;
            View.ToggleRequested -= OnToggleRequested;
            View.ChoiceRequested -= OnChoiceRequested;
        }

        private async Task OpenAsync()
        {
            IReadOnlyList<DebugPage> pages = _sections.CreatePages();
            View.ShowPages(pages);
            View.SetStatus(pages.Count == 0 ? "No debug sections in this scene." : string.Empty, false);
            await RunAsync("Open", async token =>
            {
                foreach (DebugPage page in pages)
                {
                    await page.OpenAsync(token);
                }
            }, quiet: true);
        }

        private void OnButtonRequested(DebugButton button) =>
            _ = RunAsync(button.Label, button.ExecuteAsync);

        private void OnToggleRequested(DebugToggle toggle, bool value) =>
            _ = RunAsync(toggle.Label, token => toggle.SetValueAsync(value, token));

        private void OnChoiceRequested(DebugChoice choice, int index) =>
            _ = RunAsync(choice.Label, token => choice.SelectAsync(index, token), quiet: true);

        private async void OnCloseRequested()
        {
            if (_busy)
            {
                return;
            }

            await _popups.DismissAsync(LifetimeToken);
        }

        // Runs one action at a time; the result goes to the status line and every value is read again.
        private async Task RunAsync(string label, Func<CancellationToken, Task> action, bool quiet = false)
        {
            if (_busy)
            {
                return;
            }

            _busy = true;
            View.SetBusy(true);
            try
            {
                await action(LifetimeToken);
                if (!quiet)
                {
                    View.SetStatus($"Done: {label}", false);
                }
            }
            catch (OperationCanceledException) when (LifetimeToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                View.SetStatus($"{label} failed: {exception.Message}", true);
                _log?.Error($"Debug action '{label}' failed.", exception);
            }
            finally
            {
                _busy = false;
                if (!LifetimeToken.IsCancellationRequested)
                {
                    View.SetBusy(false);
                    View.RefreshValues();
                }
            }
        }
    }
}
