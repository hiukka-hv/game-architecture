namespace Game.Gameplay
{
    internal interface IGameplayFlowHost
    {
        void Attach(IGameplayView view);

        void Detach(IGameplayView view);
    }
}
