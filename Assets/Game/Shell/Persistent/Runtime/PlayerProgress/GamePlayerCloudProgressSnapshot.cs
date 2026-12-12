namespace Game.Persistent
{
    internal sealed class GamePlayerCloudProgressSnapshot
    {
        internal enum State
        {
            Guest,
            Checking,
            AwaitingLoad,
            Deferred,
            Empty,
            Ready,
            Loading,
            Saving,
            Conflict,
            Unavailable,
            Unknown,
            Recovery,
            UploadLimit,
            ReadLimit
        }

        internal GamePlayerCloudProgressSnapshot(State status, bool isBusy, bool canSave, string messageKey,
            string localMessageKey = "ui.cloud.local_durable")
        {
            Status = status;
            IsBusy = isBusy;
            CanSave = canSave;
            MessageKey = messageKey;
            LocalMessageKey = localMessageKey;
        }

        internal State Status { get; }
        internal bool IsBusy { get; }
        internal bool CanSave { get; }
        internal string MessageKey { get; }
        internal string LocalMessageKey { get; }
    }
}
