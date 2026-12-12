namespace Game.Loading
{
    /// <summary>Registers the scene-owned loading presentation on the Unity main thread.</summary>
    public interface ILoadingFlowHost
    {
        /// <summary>Publishes readiness after cached progress is replayed successfully.</summary>
        /// <remarks>Repeated attachment of the same instance is a no-op; a different current owner is rejected.</remarks>
        void Attach(ILoadingPresentation presentation);

        /// <summary>Invalidates the current attachment only when the supplied instance owns it.</summary>
        void Detach(ILoadingPresentation presentation);
    }
}