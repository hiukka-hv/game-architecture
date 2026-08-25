namespace Game.Gameplay
{
    internal interface IGameplayRouteHost
    {
        void Attach(IGameplayView view);

        void Detach(IGameplayView view);
    }
}
