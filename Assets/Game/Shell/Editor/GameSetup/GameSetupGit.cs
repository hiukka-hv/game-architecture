using System;
using System.Diagnostics;
using System.IO;

namespace Game.Editor
{
    internal enum GameSetupGitState
    {
        Clean,
        Dirty,
        Unknown,
    }

    /// <summary>
    /// Whether a copy and its meta are committed, so Replace never drops edits git could not bring back. Tests swap
    /// <see cref="Check"/> for their own answer.
    /// </summary>
    internal static class GameSetupGit
    {
        internal static Func<string, GameSetupGitState> Check = StatusOf;

        private static GameSetupGitState StatusOf(string assetPath)
        {
            try
            {
                var start = new ProcessStartInfo("git", $"status --porcelain -- \"{assetPath}\" \"{assetPath}.meta\"")
                {
                    WorkingDirectory = Directory.GetCurrentDirectory(),
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using (Process git = Process.Start(start))
                {
                    string output = git.StandardOutput.ReadToEnd();
                    git.StandardError.ReadToEnd();
                    if (!git.WaitForExit(10000) || git.ExitCode != 0)
                    {
                        return GameSetupGitState.Unknown;
                    }

                    return string.IsNullOrWhiteSpace(output) ? GameSetupGitState.Clean : GameSetupGitState.Dirty;
                }
            }
            catch (Exception)
            {
                return GameSetupGitState.Unknown;
            }
        }
    }
}
