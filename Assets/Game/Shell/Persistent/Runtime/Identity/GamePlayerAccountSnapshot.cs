using System.Collections.Generic;
using UnityArchitect.Systems.Authentication;

namespace Game.Persistent
{
    internal sealed class GamePlayerAccountSnapshot
    {
        internal GamePlayerAccountSnapshot(PlayerAuthenticationSession session, bool isBusy,
            bool canSignOut, string messageKey, IReadOnlyList<GameLoginProviderSelection.Choice> choices,
            bool canRetryRestore = false, bool isRestoring = false)
        {
            Session = session;
            IsBusy = isBusy;
            CanSignOut = canSignOut;
            MessageKey = messageKey;
            Choices = choices;
            CanRetryRestore = canRetryRestore;
            IsRestoring = isRestoring;
        }

        internal PlayerAuthenticationSession Session { get; }
        internal bool IsBusy { get; }
        internal bool CanSignOut { get; }
        internal bool CanRetryRestore { get; }
        internal bool IsRestoring { get; }
        internal string MessageKey { get; }
        internal IReadOnlyList<GameLoginProviderSelection.Choice> Choices { get; }
    }
}
