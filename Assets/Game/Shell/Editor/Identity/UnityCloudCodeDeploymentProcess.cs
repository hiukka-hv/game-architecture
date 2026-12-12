using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Game.Editor
{
    internal sealed class UnityCloudCodeDeploymentProcess
    {
        internal async Task<string> RunAsync(string executable, IReadOnlyList<string> arguments,
            string directory, TimeSpan timeout, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ProcessStartInfo start = CreateStartInfo(executable, arguments, directory);
            using (Process process = new Process { StartInfo = start })
            using (CancellationTokenSource deadline =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                deadline.CancelAfter(timeout);
                bool started = false;
                try
                {
                    process.Start();
                    started = true;
                    process.StandardInput.Close();
                    Task<string> stdout = ReadOutputAsync(process.StandardOutput, true, deadline.Token);
                    Task<string> stderr = ReadOutputAsync(process.StandardError, false, deadline.Token);
                    await WaitForExitAsync(process, stdout, stderr, deadline.Token).ConfigureAwait(false);
                    if (process.ExitCode != 0)
                    {
                        throw new InvalidOperationException("Tool failed (exit " + process.ExitCode +
                            "). Check tool version, SDK restore/build and UGS login permissions in your terminal.");
                    }
                    return await stdout.ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new TimeoutException("Tool execution timed out.");
                }
                finally
                {
                    if (started && !process.HasExited)
                    {
                        await KillProcessTreeAsync(process).ConfigureAwait(false);
                    }
                }
            }
        }

        private static ProcessStartInfo CreateStartInfo(
            string executable, IReadOnlyList<string> arguments, string directory)
        {
            ProcessStartInfo start = new ProcessStartInfo
            {
                FileName = executable,
                Arguments = JoinArguments(arguments),
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true
            };
            start.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
            start.EnvironmentVariables["DOTNET_NOLOGO"] = "1";
            return start;
        }

        private static async Task WaitForExitAsync(
            Process process, Task<string> stdout, Task<string> stderr, CancellationToken token)
        {
            while (!process.HasExited)
            {
                token.ThrowIfCancellationRequested();
                if (stdout.IsFaulted)
                {
                    await stdout.ConfigureAwait(false);
                }
                if (stderr.IsFaulted)
                {
                    await stderr.ConfigureAwait(false);
                }
                await Task.Delay(50, token).ConfigureAwait(false);
            }
            Task streams = Task.WhenAll(stdout, stderr);
            Task expiration = Task.Delay(Timeout.Infinite, token);
            if (await Task.WhenAny(streams, expiration).ConfigureAwait(false) != streams)
            {
                token.ThrowIfCancellationRequested();
            }
            await streams.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
        }

        private static async Task KillProcessTreeAsync(Process process)
        {
            // Prefer the runtime's recursive termination API when available.
            System.Reflection.MethodInfo killTree = typeof(Process).GetMethod("Kill", new[] { typeof(bool) });
            if (killTree != null)
            {
                killTree.Invoke(process, new object[] { true });
            }
            else
            {
                process.Kill();
            }
            await Task.Run(() => process.WaitForExit(5000)).ConfigureAwait(false);
        }

        private static async Task<string> ReadOutputAsync(StreamReader reader, bool retain,
            CancellationToken cancellationToken)
        {
            StringBuilder output = new StringBuilder();
            char[] buffer = new char[4096];
            int total = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int count = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                if (count == 0)
                {
                    return output.ToString();
                }
                if (count > UnityCloudCodeDeploymentOptions.MaximumProcessOutputCharacters - total)
                {
                    throw new InvalidOperationException("Tool output exceeded the configured safety bound.");
                }
                total += count;
                if (retain)
                {
                    output.Append(buffer, 0, count);
                }
            }
        }

        internal static string JoinArguments(IReadOnlyList<string> arguments)
        {
            StringBuilder result = new StringBuilder();
            foreach (string argument in arguments)
            {
                if (argument == null || argument.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0)
                {
                    throw new ArgumentException("Invalid tool argument.");
                }
                if (result.Length > 0)
                {
                    result.Append(' ');
                }
                result.Append('"');
                int slashes = 0;
                foreach (char character in argument)
                {
                    if (character == '\\')
                    {
                        slashes++;
                        continue;
                    }
                    result.Append('\\', character == '"' ? slashes * 2 + 1 : slashes);
                    result.Append(character);
                    slashes = 0;
                }
                result.Append('\\', slashes * 2);
                result.Append('"');
            }
            return result.ToString();
        }
    }
}
