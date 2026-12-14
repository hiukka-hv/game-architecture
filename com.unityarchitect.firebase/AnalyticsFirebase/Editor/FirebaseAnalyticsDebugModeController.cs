using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    internal static class FirebaseAnalyticsDebugModeController
    {
        internal const string DefaultEnableArguments =
            "shell setprop debug.firebase.analytics.app {package}";
        internal const string DefaultDisableArguments =
            "shell setprop debug.firebase.analytics.app .none.";
        internal const string DefaultStatusArguments =
            "shell getprop debug.firebase.analytics.app";
        internal const string DefaultDevicesArguments = "devices";

        private static readonly TimeSpan CommandTimeout =
            TimeSpan.FromSeconds(10d);

        internal static string ResolveUnityAdbExecutable()
        {
            string embeddedSdkRoot = Path.Combine(
                EditorApplication.applicationContentsPath,
                "PlaybackEngines",
                "AndroidPlayer",
                "SDK");
            if (TryResolveFromSdkRoot(
                    embeddedSdkRoot,
                    out string executable))
            {
                return executable;
            }

            string[] preferenceKeys =
            {
                "AndroidSdkRoot",
                "AndroidSDKRoot"
            };

            for (int index = 0; index < preferenceKeys.Length; index++)
            {
                string sdkRoot = EditorPrefs.GetString(
                    preferenceKeys[index],
                    string.Empty);
                if (TryResolveFromSdkRoot(sdkRoot, out executable))
                {
                    return executable;
                }
            }

            string[] environmentKeys =
            {
                "ANDROID_SDK_ROOT",
                "ANDROID_HOME"
            };

            for (int index = 0; index < environmentKeys.Length; index++)
            {
                string sdkRoot = Environment.GetEnvironmentVariable(
                    environmentKeys[index]);
                if (TryResolveFromSdkRoot(sdkRoot, out executable))
                {
                    return executable;
                }
            }

            return IsWindows() ? "adb.exe" : "adb";
        }

        internal static bool IsExplicitExecutableAvailable(
            string value,
            string workingDirectory)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string executable = value.Trim();
            if (Path.IsPathRooted(executable))
            {
                return File.Exists(executable);
            }

            bool hasDirectory = executable.IndexOf(
                                    Path.DirectorySeparatorChar) >= 0 ||
                                executable.IndexOf(
                                    Path.AltDirectorySeparatorChar) >= 0;
            if (!hasDirectory)
            {
                return IsExecutableOnPath(executable);
            }

            try
            {
                string root = string.IsNullOrWhiteSpace(workingDirectory)
                    ? Environment.CurrentDirectory
                    : workingDirectory.Trim();
                return File.Exists(Path.GetFullPath(
                    Path.Combine(root, executable)));
            }
            catch
            {
                return false;
            }
        }

        internal static string ResolveAndroidPackageId()
        {
            return PlayerSettings.GetApplicationIdentifier(
                NamedBuildTarget.Android);
        }

        internal static Command CreateCommand(
            string executable,
            string workingDirectory,
            string argumentTemplate,
            string packageId,
            string deviceId)
        {
            string resolvedExecutable = string.IsNullOrWhiteSpace(executable)
                ? ResolveUnityAdbExecutable()
                : executable.Trim();
            string arguments = ExpandArguments(
                argumentTemplate,
                packageId,
                deviceId);
            return new Command(
                resolvedExecutable,
                workingDirectory?.Trim() ?? string.Empty,
                arguments);
        }

        internal static Task<Result> ExecuteAsync(
            Command command,
            CancellationToken cancellationToken)
        {
            return Task.Run(
                () => Execute(command, cancellationToken),
                cancellationToken);
        }

        internal static IReadOnlyList<Device> ParseDevices(string output)
        {
            var devices = new List<Device>();
            if (string.IsNullOrWhiteSpace(output))
            {
                return devices;
            }

            string[] lines = output.Split(
                new[] { '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index].Trim();
                if (line.Length == 0 ||
                    line.StartsWith(
                        "List of devices",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string[] parts = line.Split(
                    (char[])null,
                    StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && IsDeviceState(parts[1]))
                {
                    devices.Add(new Device(parts[0], parts[1]));
                }
            }

            return devices;
        }

        private static bool IsDeviceState(string state)
        {
            switch (state)
            {
                case "device":
                case "offline":
                case "unauthorized":
                case "recovery":
                case "sideload":
                case "bootloader":
                case "authorizing":
                case "connecting":
                case "rescue":
                case "no":
                    return true;
                default:
                    return false;
            }
        }

        private static Result Execute(
            Command command,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(command.Executable))
            {
                return Result.Failure("ADB executable is empty.");
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = command.Executable,
                Arguments = command.Arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            if (!string.IsNullOrWhiteSpace(command.WorkingDirectory))
            {
                startInfo.WorkingDirectory = command.WorkingDirectory;
            }

            try
            {
                using (var process = new Process { StartInfo = startInfo })
                {
                    if (!process.Start())
                    {
                        return Result.Failure("ADB process did not start.");
                    }

                    Task<string> output =
                        process.StandardOutput.ReadToEndAsync();
                    Task<string> error =
                        process.StandardError.ReadToEndAsync();
                    var stopwatch = Stopwatch.StartNew();

                    while (!process.WaitForExit(100) || !output.IsCompleted || !error.IsCompleted)
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            TryKill(process);
                            return Result.Failure("ADB command cancelled.");
                        }

                        if (stopwatch.Elapsed >= CommandTimeout)
                        {
                            TryKill(process);
                            return Result.Failure(
                                $"ADB command timed out after {CommandTimeout.TotalSeconds} seconds.");
                        }

                        if (process.HasExited)
                        {
                            Thread.Sleep(100);
                        }
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    string standardOutput =
                        output.GetAwaiter().GetResult().Trim();
                    string standardError =
                        error.GetAwaiter().GetResult().Trim();
                    return new Result(
                        process.ExitCode == 0,
                        process.ExitCode,
                        standardOutput,
                        standardError);
                }
            }
            catch (Exception exception)
            {
                return Result.Failure(exception.Message);
            }
        }

        private static string ExpandArguments(
            string template,
            string packageId,
            string deviceId)
        {
            string arguments = (template ?? string.Empty)
                .Replace("{package}", QuoteArgument(packageId))
                .Replace("{device}", QuoteArgument(deviceId));

            if (!string.IsNullOrWhiteSpace(deviceId) &&
                arguments.IndexOf(
                    "-s ",
                    StringComparison.Ordinal) < 0 &&
                (template ?? string.Empty).IndexOf(
                    "{device}",
                    StringComparison.Ordinal) < 0)
            {
                arguments = "-s " + QuoteArgument(deviceId) + " " +
                            arguments;
            }

            return arguments.Trim();
        }

        private static bool TryResolveFromSdkRoot(
            string sdkRoot,
            out string executable)
        {
            executable = string.Empty;
            if (string.IsNullOrWhiteSpace(sdkRoot))
            {
                return false;
            }

            string executableName = IsWindows() ? "adb.exe" : "adb";
            string candidate = Path.Combine(
                sdkRoot.Trim(),
                "platform-tools",
                executableName);
            if (!File.Exists(candidate))
            {
                return false;
            }

            executable = candidate;
            return true;
        }

        private static bool IsExecutableOnPath(string executable)
        {
            string pathValue = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrWhiteSpace(pathValue))
            {
                return false;
            }

            string[] directories = pathValue.Split(
                new[] { Path.PathSeparator },
                StringSplitOptions.RemoveEmptyEntries);
            for (int index = 0; index < directories.Length; index++)
            {
                try
                {
                    string candidate = Path.Combine(
                        directories[index].Trim(),
                        executable);
                    if (File.Exists(candidate) ||
                        IsWindows() &&
                        !Path.HasExtension(candidate) &&
                        File.Exists(candidate + ".exe"))
                    {
                        return true;
                    }
                }
                catch
                {
                    // Ignore malformed PATH entries and continue searching.
                }
            }

            return false;
        }

        private static string QuoteArgument(string value)
        {
            string normalized = value?.Trim() ?? string.Empty;
            if (normalized.Length == 0)
            {
                return string.Empty;
            }

            if (normalized.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
            {
                return normalized;
            }

            return "\"" + normalized.Replace("\"", "\\\"") + "\"";
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch
            {
                // The original cancellation or timeout remains authoritative.
            }
        }

        private static bool IsWindows()
        {
            return Environment.OSVersion.Platform == PlatformID.Win32NT;
        }

        internal readonly struct Command
        {
            internal string Executable { get; }
            internal string WorkingDirectory { get; }
            internal string Arguments { get; }

            internal Command(
                string executable,
                string workingDirectory,
                string arguments)
            {
                Executable = executable;
                WorkingDirectory = workingDirectory;
                Arguments = arguments;
            }

            public override string ToString()
            {
                return Executable + " " + Arguments;
            }
        }

        internal readonly struct Result
        {
            internal bool Succeeded { get; }
            internal int ExitCode { get; }
            internal string Output { get; }
            internal string Error { get; }

            internal string Message
            {
                get
                {
                    if (Succeeded && !string.IsNullOrWhiteSpace(Output))
                    {
                        return Output;
                    }

                    if (!string.IsNullOrWhiteSpace(Error))
                    {
                        return Error;
                    }

                    return Succeeded
                        ? "Command completed."
                        : $"Command failed with exit code {ExitCode}.";
                }
            }

            internal Result(
                bool succeeded,
                int exitCode,
                string output,
                string error)
            {
                Succeeded = succeeded;
                ExitCode = exitCode;
                Output = output ?? string.Empty;
                Error = error ?? string.Empty;
            }

            internal static Result Failure(string error)
            {
                return new Result(false, -1, string.Empty, error);
            }
        }

        internal readonly struct Device
        {
            internal string Id { get; }
            internal string State { get; }

            internal Device(string id, string state)
            {
                Id = id;
                State = state;
            }
        }
    }
}
