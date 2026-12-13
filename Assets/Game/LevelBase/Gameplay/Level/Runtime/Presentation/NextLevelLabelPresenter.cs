using System;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Localization;

namespace Game.Gameplay
{
    /// <summary>Writes the next level into its label when the screen opens and when the language changes.</summary>
    public sealed class NextLevelLabelPresenter : Presenter<INextLevelLabelView>
    {
        private readonly ILevelContinuation _levels;
        private readonly ILocalizationService _localization;

        public NextLevelLabelPresenter(INextLevelLabelView view, ILevelContinuation levels,
            ILocalizationService localization) : base(view)
        {
            _levels = levels ?? throw new ArgumentNullException(nameof(levels));
            _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        }

        protected override void OnInitialize()
        {
            _localization.LocaleChanged += OnLocaleChanged;
            Refresh();
        }

        protected override void OnDispose()
        {
            _localization.LocaleChanged -= OnLocaleChanged;
        }

        private void OnLocaleChanged(string locale)
        {
            Refresh();
        }

        // Before the player's progress is open there is no level to name, so the label stays empty.
        private void Refresh()
        {
            int number = _levels.NextLevelNumber;
            View.ShowText(number > 0 ? _localization.Format(View.LabelKey, number) : string.Empty);
        }
    }
}
