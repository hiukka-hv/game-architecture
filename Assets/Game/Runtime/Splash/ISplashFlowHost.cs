namespace Game.Splash
{
    public interface ISplashFlowHost
    {
        void Attach(
            ISplashPresentation presentation);

        void Detach(
            ISplashPresentation presentation);
    }
}