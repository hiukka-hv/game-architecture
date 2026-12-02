using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal sealed class UnityAutomationFileStore
    {
        private static readonly Encoding Utf8WithoutBom =
            new UTF8Encoding(false);

        private readonly string _rootDirectory;

        public UnityAutomationFileStore(string rootDirectory = null)
        {
            _rootDirectory = Path.GetFullPath(
                rootDirectory ??
                UnityAutomationProtocol.RootDirectory);
        }

        public string RequestPath =>
            Path.Combine(_rootDirectory, "request.json");
        public string ActivePath =>
            Path.Combine(_rootDirectory, "active.json");
        public string ResultPath =>
            Path.Combine(_rootDirectory, "result.json");
        public string TestResultsDirectory =>
            Path.Combine(_rootDirectory, "TestResults");

        public bool HasRequest => File.Exists(RequestPath);
        public bool HasActive => File.Exists(ActivePath);

        public bool TryReadRequest(
            out UnityAutomationProtocol.Request request,
            out string reason)
        {
            return TryReadJson(RequestPath, out request, out reason);
        }

        public bool TryReadActive(
            out UnityAutomationProtocol.ActiveState active,
            out string reason)
        {
            return TryReadJson(ActivePath, out active, out reason);
        }

        public void WriteActive(
            UnityAutomationProtocol.ActiveState active)
        {
            WriteJsonAtomic(ActivePath, active);
        }

        public void WriteResult(UnityAutomationProtocol.Result result)
        {
            WriteJsonAtomic(ResultPath, result);
        }

        public void DeleteResult()
        {
            DeleteIfExists(ResultPath);
        }

        public void DeleteRequestIfToken(string token)
        {
            if (!TryReadRequest(
                    out UnityAutomationProtocol.Request request,
                    out _) ||
                request.Token != token)
            {
                return;
            }

            DeleteIfExists(RequestPath);
        }

        public void DeleteActiveIfToken(string token)
        {
            if (!TryReadActive(
                    out UnityAutomationProtocol.ActiveState active,
                    out _) ||
                active.Request == null ||
                active.Request.Token != token)
            {
                return;
            }

            DeleteIfExists(ActivePath);
        }

        public string GetTestResultPath(string token)
        {
            return Path.Combine(
                TestResultsDirectory,
                $"{token}.xml");
        }

        private static bool TryReadJson<T>(
            string path,
            out T value,
            out string reason)
            where T : class
        {
            value = null;
            if (!File.Exists(path))
            {
                reason = $"Automation file '{path}' does not exist.";
                return false;
            }

            try
            {
                value = JsonUtility.FromJson<T>(
                    File.ReadAllText(path, Utf8WithoutBom));
            }
            catch (Exception exception)
            {
                reason =
                    $"Could not read automation file '{path}': " +
                    exception.Message;
                return false;
            }

            if (value == null)
            {
                reason = $"Automation file '{path}' contains invalid JSON.";
                return false;
            }

            reason = null;
            return true;
        }

        private static void WriteJsonAtomic<T>(string path, T value)
        {
            WriteTextAtomic(path, JsonUtility.ToJson(value, true) + "\n");
        }

        internal static void WriteTextAtomic(string path, string text)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporaryPath = Path.Combine(
                directory ?? string.Empty,
                $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

            try
            {
                File.WriteAllText(temporaryPath, text, Utf8WithoutBom);

                if (File.Exists(path))
                {
                    File.Replace(temporaryPath, path, null);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
            }
            finally
            {
                DeleteIfExists(temporaryPath);
            }
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
