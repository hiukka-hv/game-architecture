using System;
using System.IO;

namespace Game.Persistent
{
    internal sealed class GamePlayerAccountDiagnostic
    {
        internal GamePlayerAccountDiagnostic(string operation, string stage, long durationMs, Exception exception)
        {
            Operation = operation;
            Stage = stage;
            DurationMs = durationMs;
            ExceptionType = Classify(exception);
        }

        internal string Operation { get; }
        internal string Stage { get; }
        internal long DurationMs { get; }
        internal string ExceptionType { get; }

        public override string ToString()
            => $"Player account: operation={Operation}; stage={Stage}; " +
               $"durationMs={DurationMs}; exception={ExceptionType}";

        private static string Classify(Exception exception)
        {
            switch (exception)
            {
                case OperationCanceledException _:
                    return nameof(OperationCanceledException);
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
