namespace Game.Gameplay
{
    internal interface IGameplayRouteHost
    {
        void Attach(
            IGameplayView view,
            GameplaySceneContext sceneContext);

        void Detach(
            IGameplayView view,
            GameplaySceneContext sceneContext);

        /// <summary>The pause popup route of the mode being played, or <paramref name="fallback"/> when it names none.</summary>
        string PausePopupRoute(string fallback);
    }
}
