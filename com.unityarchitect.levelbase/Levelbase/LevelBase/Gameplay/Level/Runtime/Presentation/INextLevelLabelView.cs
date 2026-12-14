using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Gameplay
{
    /// <summary>A label that names the level Play opens next.</summary>
    public interface INextLevelLabelView : IPresenterView
    {
        /// <summary>Localization key formatted with the level number, e.g. "Level {0}".</summary>
        string LabelKey { get; }

        void ShowText(string value);
    }
}
