using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Gameplay
{
    /// <summary>
    /// The gameplay screen: only where UI levels go. Its controls (pause, return to menu) belong to each mode's HUD,
    /// which drives them through <see cref="IGameplayControls"/>.
    /// </summary>
    public interface IGameplayView : IPresenterView
    {
        Transform ContentRoot { get; }
    }
}
