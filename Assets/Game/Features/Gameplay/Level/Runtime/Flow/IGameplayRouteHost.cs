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
    }
}
