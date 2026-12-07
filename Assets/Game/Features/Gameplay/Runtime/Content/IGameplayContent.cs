namespace Game.Gameplay
{
    /// <summary>
    /// The gameplay route content while gameplay is open: the <see cref="GameplayContent"/> asset and the services
    /// built from it, such as the mission session factory. Scene services and modes resolve route content through it.
    /// Main thread only.
    /// </summary>
    public interface IGameplayContent
    {
        bool IsLoaded { get; }

        /// <summary>The loaded content; throws outside the gameplay route.</summary>
        GameplayContent Content { get; }

        /// <summary>Returns a piece of route content by type; throws when gameplay is not open or nothing matches.</summary>
        T Require<T>() where T : class;
    }
}
