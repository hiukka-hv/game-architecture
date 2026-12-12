using System;
using System.IO;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    /// <summary>A bounded support record. Never retains provider text, exceptions or player data.</summary>
    internal sealed class GamePlayerCloudDiagnostic
    {
        internal GamePlayerCloudDiagnostic(
            GamePlayerCloudOperation operation,
            GamePlayerCloudStage stage,
            GamePlayerCloudFailureKind kind,
            Exception exception = null,
            PlayerProgressCloudReadStatus? readStatus = null,
            PlayerProgressCloudWriteStatus? writeStatus = null,
            PlayerProgressCommitStatus? commitStatus = null,
            PlayerProgressPreparationStatus? preparationStatus = null,
            VersionedSaveLoadStatus? loadStatus = null)
        {
            Operation = operation;
            Stage = stage;
            Kind = kind;
            ExceptionType = ClassifyException(exception);
            CapacityKind = (exception as PlayerProgressCapacityExceededException)?.Kind;
            ReadStatus = readStatus;
            WriteStatus = writeStatus;
            CommitStatus = commitStatus;
            PreparationStatus = preparationStatus;
            LoadStatus = loadStatus;
        }

        internal GamePlayerCloudOperation Operation { get; }
        internal GamePlayerCloudStage Stage { get; }
        internal GamePlayerCloudFailureKind Kind { get; }
        internal string ExceptionType { get; }
        internal PlayerProgressCapacityKind? CapacityKind { get; }
        internal PlayerProgressCloudReadStatus? ReadStatus { get; }
        internal PlayerProgressCloudWriteStatus? WriteStatus { get; }
        internal PlayerProgressCommitStatus? CommitStatus { get; }
        internal PlayerProgressPreparationStatus? PreparationStatus { get; }
        internal VersionedSaveLoadStatus? LoadStatus { get; }

        public override string ToString()
        {
            return $"Player cloud: operation={Operation}; stage={Stage}; kind={Kind}; " +
                $"exception={ExceptionType}; capacity={CapacityKind}; read={ReadStatus}; " +
                $"write={WriteStatus}; commit={CommitStatus}; preparation={PreparationStatus}; load={LoadStatus}";
        }

        private static string ClassifyException(Exception exception)
        {
            // Do not use GetType().Name or exception.ToString(): provider-defined text is not trusted.
            switch (exception)
            {
                case null:
                    return "None";
                case OperationCanceledException _:
                    return nameof(OperationCanceledException);
                case PlayerProgressCapacityExceededException _:
                    return nameof(PlayerProgressCapacityExceededException);
                case TimeoutException _:
                    return nameof(TimeoutException);
                case UnauthorizedAccessException _:
                    return nameof(UnauthorizedAccessException);
                case IOException _:
                    return nameof(IOException);
                case InvalidOperationException _:
                    return nameof(InvalidOperationException);
                case ArgumentException _:
                    return nameof(ArgumentException);
                default:
                    return "Unexpected";
            }
        }
    }
}
