using System;

namespace UnityArchitect.Systems.Authentication
{
    /// <summary>
    /// Optional authority capability. Tells the application that the observable session may have changed, so a UI or
    /// coordinator can read <see cref="IPlayerAuthenticationService.CurrentSession"/> again instead of polling.
    /// </summary>
    /// <remarks>
    /// Raised on the implementation's owning thread after a command finishes and after the underlying SDK reports a
    /// sign-in, sign-out, expiry or player change. It is a hint: the identity may be unchanged. A failing subscriber
    /// is reported and does not affect the others or the command.
    /// </remarks>
    public interface IPlayerAuthenticationSessionObserver
    {
        event Action SessionChanged;
    }
}
