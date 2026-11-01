using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    // Keep the exact historical SHA-256 value so editor preferences, Task
    // history, Knowledge and Test ledgers remain readable after the refactor.
    internal static class WorkspaceProjectIdentity
    {
        internal static string ProjectId
        {
            get
            {
                using (var hash = SHA256.Create())
                    return System.BitConverter.ToString(hash.ComputeHash(
                        Encoding.UTF8.GetBytes(Application.dataPath)))
                        .Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
