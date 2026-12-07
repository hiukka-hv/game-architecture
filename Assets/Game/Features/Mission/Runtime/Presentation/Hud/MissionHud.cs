using System;
using UnityArchitect.Systems.Localization;

namespace Game.Mission
{
    /// <summary>
    /// Renders mission snapshots and locale changes into a <see cref="MissionHudView"/> for one attempt; disposing
    /// it stops listening. Main thread only.
    /// </summary>
    internal sealed class MissionHud : IDisposable
    {
        private readonly MissionHudView _view;
        private readonly ILocalizationService _localization;
        private readonly IDisposable _subscription;
        private MissionSnapshot _latest;
        private bool _disposed;

        public MissionHud(
            MissionHudView view,
            MissionConfig config,
            MissionSnapshotEventChannel snapshots,
            ILocalizationService localization)
        {
            _view = view ? view : throw new ArgumentNullException(nameof(view));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            _view.ValidateConfiguration();
            Render(new MissionSnapshot(0, config.TargetEnergy, config.DurationSeconds, false, false, false));
            _localization.LocaleChanged += OnLocaleChanged;
            _subscription = (snapshots ?? throw new ArgumentNullException(nameof(snapshots))).Subscribe(Render);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _localization.LocaleChanged -= OnLocaleChanged;
            _subscription.Dispose();
        }

        private void OnLocaleChanged(string locale) => Render(_latest);

        private void Render(MissionSnapshot snapshot)
        {
            if (_disposed)
            {
                return;
            }

            _latest = snapshot;
            _view.SetTimerText(_localization.Format("ui.gameplay.timer", (int)Math.Ceiling(snapshot.RemainingSeconds)));
            _view.SetObjectiveText(
                _localization.Format("ui.gameplay.objective", snapshot.CollectedEnergy, snapshot.TargetEnergy));
        }
    }
}
