using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;

namespace UnityLiveBridge.Editor
{
    [InitializeOnLoad]
    internal static class BridgeNgrok
    {
        private static Process process;
        private static volatile string errorCode = "";
        private const string TokenKey = "UnityLiveBridge.NgrokSessionToken";
        public static string Token { get { return SessionState.GetString(TokenKey, ""); } set { SessionState.SetString(TokenKey, value ?? ""); } }
        public static string ErrorCode { get { return errorCode; } }
        public static bool Running { get { try { return process != null && !process.HasExited; } catch { return false; } } }
        static BridgeNgrok()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
        }
        public static void Start(int port, string origin)
        {
            Stop(); errorCode = "";
            string executable = ResolveExecutable();
            if (string.IsNullOrEmpty(executable)) throw new Exception("ngrok is not installed or selected. Use Download ngrok, install/extract the agent, then select its executable. No administrator access is needed for an extracted binary.");
            var info = new ProcessStartInfo {
                FileName = executable,
                Arguments = "http http://127.0.0.1:" + port + " --url " + BridgeSetup.Quote(origin) + " --inspect=false --log stdout --log-format json",
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            string token = Token.Trim();
            if (token.Length > 0) info.EnvironmentVariables["NGROK_AUTHTOKEN"] = token;
            // Otherwise ngrok uses its own local credential configuration/environment.
            process = new Process { StartInfo = info };
            process.OutputDataReceived += CaptureErrorCode;
            process.ErrorDataReceived += CaptureErrorCode;
            try
            {
                if (!process.Start()) throw new Exception();
                process.BeginOutputReadLine(); process.BeginErrorReadLine();
            }
            catch { Stop(); throw new Exception("Could not launch ngrok. Check the selected executable and operating system permissions."); }
        }
        private static void CaptureErrorCode(object sender, DataReceivedEventArgs args)
        {
            // Never retain raw provider output: it can contain credentials and request data.
            if (args.Data == null) return;
            string code = ExtractErrorCode(args.Data);
            if (code.Length > 0) errorCode = code;
        }
        internal static string ExtractErrorCode(string output)
        {
            Match match = Regex.Match(output ?? "", @"\bERR_NGROK_[0-9]+\b");
            return match.Success ? match.Value : "";
        }
        public static string ResolveExecutable()
        {
            string selected = BridgeSettings.instance.ngrokExecutable;
            if (!string.IsNullOrWhiteSpace(selected)) return Path.IsPathRooted(selected) && File.Exists(selected) ? selected : "";
            string name = UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WindowsEditor ? "ngrok.exe" : "ngrok";
            foreach (string directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                try { if (!Path.IsPathRooted(directory)) continue; string candidate = Path.Combine(directory, name); if (File.Exists(candidate)) return candidate; } catch { }
            }
            return "";
        }
        public static void Stop()
        {
            if (process == null) return;
            try { if (!process.HasExited) { process.Kill(); process.WaitForExit(1000); } } catch { }
            process.Dispose(); process = null;
        }
    }
}
