namespace Game.Persistent
{
    internal enum GamePlayerCloudStage
    {
        ValidateState,
        ValidateIdentity,
        CaptureRead,
        ReadCloud,
        CloseRead,
        ValidateImport,
        ReadDecision,
        WriteDecision,
        SaveLocal,
        Reload,
        CaptureWrite,
        Encode,
        PrepareUpload,
        BeginSubmission,
        WriteCloud,
        AcknowledgeUpload,
        CloseWrite,
        CancelUnsubmittedUpload,
        ReconcileConditionalUpload,
        CancelPreparedUpload
    }
}
