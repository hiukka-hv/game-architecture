namespace Game.Loading
{
    public interface ILoadingFlowHost
    {
        void Attach(
            ILoadingPresentation presentation);

        void Detach(
            ILoadingPresentation presentation);
    }
}