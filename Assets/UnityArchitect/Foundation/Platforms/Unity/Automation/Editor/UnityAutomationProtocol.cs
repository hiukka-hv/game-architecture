using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Platforms.Unity.Automation.Editor.Tests")]

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static partial class UnityAutomationProtocol
    {
        public const int SchemaVersion = 1;
        public const string CompileOperation = "compile";
        public const string TestOperation = "test";
        public const string CommandOperation = "command";
        public const string EditMode = "EditMode";
        public const string UnityTestRunner = "unity-test-runner";
        public const string NUnitContractRunner = "nunit-contract";
        public const string PassedStatus = "passed";
        public const string FailedStatus = "failed";
        public const string RejectedStatus = "rejected";
        public const string RootDirectory =
            "Library/UnityArchitect/Automation";

        public const string ImportingStage = "importing";
        public const string AwaitingCompilationStage =
            "awaitingCompilation";
        public const string CompilingStage = "compiling";
        public const string AwaitingReloadStage = "awaitingReload";
        public const string TestingStage = "testing";
        public const string PlayingStage = "playing";

        internal const int MaximumTestFailures = 100;
        private const int MinimumTimeoutSeconds = 5;
        private const int MaximumTimeoutSeconds = 600;
        private const int TokenLength = 32;
        private const int Sha256Length = 64;

        public static bool TryValidateRequest(Request request, DateTime utcNow, out string reason)
        {
            if (request == null)
            {
                reason = "The automation request could not be parsed.";
                return false;
            }

            if (!TryValidateIdentity(request, out reason) ||
                !TryValidateTestSelection(request, out reason) ||
                !TryValidateCommand(request, out reason) ||
                !TryValidateTiming(request, utcNow, out reason))
            {
                return false;
            }

            return UnityAutomationSourceSnapshot.TryValidateDeclared(
                request.SourceEntries,
                request.SourceHash,
                out reason);
        }

        private static bool TryValidateIdentity(Request request, out string reason)
        {
            if (request.SchemaVersion != SchemaVersion)
            {
                reason =
                    $"Unsupported automation schema {request.SchemaVersion}.";
                return false;
            }

            if (!IsLowerHex(request.Token, TokenLength))
            {
                reason =
                    "The request token must be a lowercase GUID without " +
                    "separators.";
                return false;
            }

            if (request.Operation != CompileOperation &&
                request.Operation != TestOperation &&
                request.Operation != CommandOperation)
            {
                reason = $"Unsupported operation '{request.Operation}'.";
                return false;
            }

            if (!IsLowerHex(request.SourceHash, Sha256Length))
            {
                reason =
                    "The request source hash must be a lowercase SHA-256.";
                return false;
            }

            if (request.SourceEntries == null ||
                request.SourceEntries.Length == 0)
            {
                reason = "At least one source entry is required.";
                return false;
            }

            if (!TryValidateStrings(request.RequiredAssemblies, "required assembly", true, out reason))
            {
                return false;
            }

            reason = null;
            return true;
        }

        private static bool TryValidateTestSelection(Request request, out string reason)
        {
            if (request.Operation == TestOperation &&
                request.TestMode != EditMode)
            {
                reason =
                    "The initial bridge supports focused Edit Mode tests only.";
                return false;
            }

            if (request.Operation != TestOperation &&
                request.TestRunner != UnityTestRunner)
            {
                reason = "Only test requests can select a test runner.";
                return false;
            }

            if (request.Operation == TestOperation &&
                request.TestRunner != UnityTestRunner &&
                request.TestRunner != NUnitContractRunner)
            {
                reason =
                    $"Unsupported test runner '{request.TestRunner}'.";
                return false;
            }

            if (request.Operation != TestOperation &&
                !string.IsNullOrEmpty(request.TestMode))
            {
                reason = "Only test requests can specify a test mode.";
                return false;
            }

            if (!TryValidateStrings(request.TestNames, "test name", false, out reason))
            {
                return false;
            }

            if (request.Operation == TestOperation &&
                request.TestRunner == NUnitContractRunner &&
                (request.TestNames == null ||
                 request.TestNames.Length == 0))
            {
                reason =
                    "The NUnit contract runner requires at least one exact " +
                    "fixture name.";
                return false;
            }

            reason = null;
            return true;
        }

        private static bool TryValidateCommand(Request request, out string reason)
        {
            bool isCommand = request.Operation == CommandOperation;
            if (!isCommand)
            {
                reason = string.IsNullOrEmpty(request.CommandName)
                    ? null
                    : "Only command requests can name a command.";
                return reason == null;
            }

            if (!IsCommandName(request.CommandName))
            {
                reason = "A command request needs a command name such as 'prefab.render'.";
                return false;
            }

            if (request.TestNames != null && request.TestNames.Length > 0)
            {
                reason = "Command requests must not name tests.";
                return false;
            }

            reason = null;
            return true;
        }

        internal static bool IsCommandName(string value)
        {
            if (string.IsNullOrEmpty(value) || value[0] == '.' || value[value.Length - 1] == '.')
            {
                return false;
            }

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                bool allowed = (character >= 'a' && character <= 'z') ||
                               (character == '.' && value[index - 1] != '.');
                if (!allowed)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryValidateTiming(Request request, DateTime utcNow, out string reason)
        {
            if (request.TimeoutSeconds < MinimumTimeoutSeconds ||
                request.TimeoutSeconds > MaximumTimeoutSeconds)
            {
                reason =
                    $"Timeout must be between {MinimumTimeoutSeconds} and " +
                    $"{MaximumTimeoutSeconds} seconds.";
                return false;
            }

            if (!DateTime.TryParse(
                    request.RequestedUtc,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal |
                    DateTimeStyles.AdjustToUniversal,
                    out DateTime requestedUtc))
            {
                reason = "The request timestamp is invalid.";
                return false;
            }

            if (requestedUtc > utcNow.AddMinutes(1d))
            {
                reason = "The request timestamp is in the future.";
                return false;
            }

            if (utcNow > requestedUtc.AddSeconds(request.TimeoutSeconds))
            {
                reason =
                    "The automation request expired before processing.";
                return false;
            }

            reason = null;
            return true;
        }

        public static bool IsExpired(Request request, DateTime utcNow)
        {
            return request == null ||
                   !DateTime.TryParse(
                       request.RequestedUtc,
                       CultureInfo.InvariantCulture,
                       DateTimeStyles.AssumeUniversal |
                       DateTimeStyles.AdjustToUniversal,
                       out DateTime requestedUtc) ||
                   utcNow > requestedUtc.AddSeconds(request.TimeoutSeconds);
        }

        internal static string ToProjectRelativePath(string fullPath)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string relativePath = Path.GetFullPath(fullPath)
                .Substring(projectRoot.Length)
                .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return relativePath.Replace('\\', '/');
        }

        public static string UtcTimestamp(DateTime utcNow)
        {
            return utcNow.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        }

        private static bool TryValidateStrings(
            IReadOnlyCollection<string> values,
            string label,
            bool requireValue,
            out string reason)
        {
            if (values == null || values.Count == 0)
            {
                if (requireValue)
                {
                    reason = $"At least one {label} is required.";
                    return false;
                }

                reason = null;
                return true;
            }

            if (values.Any(string.IsNullOrWhiteSpace))
            {
                reason = $"Every {label} must be non-empty.";
                return false;
            }

            if (values.Distinct(StringComparer.Ordinal).Count() !=
                values.Count)
            {
                reason = $"Duplicate {label} values are not allowed.";
                return false;
            }

            reason = null;
            return true;
        }

        internal static bool IsLowerHex(string value, int length)
        {
            if (string.IsNullOrEmpty(value) || value.Length != length)
            {
                return false;
            }

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                bool isDigit = character >= '0' && character <= '9';
                bool isLowerHex = character >= 'a' && character <= 'f';
                if (!isDigit && !isLowerHex)
                {
                    return false;
                }
            }

            return true;
        }

        [Serializable]
        internal sealed class Request
        {
            [SerializeField]
            private int schemaVersion;
            [SerializeField]
            private string token;
            [SerializeField]
            private string operation;
            [SerializeField]
            private string sourceHash;
            [SerializeField]
            private SourceEntry[] sourceEntries;
            [SerializeField]
            private string[] requiredAssemblies;
            [SerializeField]
            private string testMode;
            [SerializeField]
            private string testRunner;
            [SerializeField]
            private string[] testNames;
            [SerializeField]
            private int timeoutSeconds;
            [SerializeField]
            private string requestedUtc;
            [SerializeField]
            private string commandName;
            [SerializeField]
            private string commandArguments;

            public Request(
                string token,
                string operation,
                string sourceHash,
                SourceEntry[] sourceEntries,
                string[] requiredAssemblies,
                string testMode,
                string[] testNames,
                int timeoutSeconds,
                string requestedUtc,
                string testRunner = null,
                string commandName = null,
                string commandArguments = null)
            {
                schemaVersion = UnityAutomationProtocol.SchemaVersion;
                this.token = token;
                this.operation = operation;
                this.sourceHash = sourceHash;
                this.sourceEntries = sourceEntries;
                this.requiredAssemblies = requiredAssemblies;
                this.testMode = testMode;
                this.testRunner = testRunner;
                this.testNames = testNames;
                this.timeoutSeconds = timeoutSeconds;
                this.requestedUtc = requestedUtc;
                this.commandName = commandName;
                this.commandArguments = commandArguments;
            }

            public int SchemaVersion => schemaVersion;
            public string Token => token;
            public string Operation => operation;
            public string SourceHash => sourceHash;
            public SourceEntry[] SourceEntries => sourceEntries;
            public string[] RequiredAssemblies => requiredAssemblies;
            public string TestMode => testMode;
            public string TestRunner =>
                string.IsNullOrEmpty(testRunner)
                    ? UnityAutomationProtocol.UnityTestRunner
                    : testRunner;
            public string[] TestNames => testNames;
            public int TimeoutSeconds => timeoutSeconds;
            public string RequestedUtc => requestedUtc;
            public string CommandName => commandName;
            public string CommandArguments => string.IsNullOrEmpty(commandArguments) ? "{}" : commandArguments;
        }

        [Serializable]
        internal sealed class SourceEntry
        {
            [SerializeField]
            private string path;
            [SerializeField]
            private bool exists;
            [SerializeField]
            private string sha256;

            public SourceEntry(string path, bool exists, string sha256)
            {
                this.path = path;
                this.exists = exists;
                this.sha256 = sha256;
            }

            public string Path => path;
            public bool Exists => exists;
            public string Sha256 => sha256;
        }

        [Serializable]
        internal sealed class CompilerDiagnostic
        {
            [SerializeField]
            private string assembly;
            [SerializeField]
            private string severity;
            [SerializeField]
            private string file;
            [SerializeField]
            private int line;
            [SerializeField]
            private int column;
            [SerializeField]
            private string message;

            public CompilerDiagnostic(
                string assembly,
                string severity,
                string file,
                int line,
                int column,
                string message)
            {
                this.assembly = assembly;
                this.severity = severity;
                this.file = file;
                this.line = line;
                this.column = column;
                this.message = message;
            }

            public string Severity => severity;
        }

        [Serializable]
        internal sealed class TestFailure
        {
            [SerializeField]
            private string fullName;
            [SerializeField]
            private string resultState;
            [SerializeField]
            private string message;
            [SerializeField]
            private string stackTrace;

            public TestFailure(string fullName, string resultState, string message, string stackTrace)
            {
                this.fullName = fullName;
                this.resultState = resultState;
                this.message = message;
                this.stackTrace = stackTrace;
            }
        }
    }
}
