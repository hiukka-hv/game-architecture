namespace Game.Splash
{
    /// <summary>Registers the scene-owned splash presentation on the Unity main thread.</summary>
    public interface ISplashFlowHost
    {
        /// <summary>Publishes the presentation to waiting operations.</summary>
        /// <remarks>Repeated attachment of the same instance is a no-op; a different current owner is rejected.</remarks>
        void Attach(ISplashPresentation presentation);

        /// <summary>Invalidates the current attachment only when the supplied instance owns it.</summary>
        void Detach(ISplashPresentation presentation);
    }
}