using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityArchitect.Systems.Authentication;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    /// <summary>Non-secret resume context only. The Unity SDK remains the sole credential store.</summary>
    public sealed class UnityAuthenticationSessionStore : UnityPlayerAuthenticationService.ISessionStore
    {
        private readonly string _key;

        public UnityAuthenticationSessionStore(string projectId, string environmentName, string sdkProfile)
        {
            if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(environmentName) ||
                string.IsNullOrWhiteSpace(sdkProfile))
            {
                throw new ArgumentException("A resume store requires the exact SDK context.");
            }
            string context = projectId.Length + ":" + projectId + environmentName.Length + ":" +
                environmentName + sdkProfile.Length + ":" + sdkProfile;
            using (SHA256 sha = SHA256.Create())
            {
                _key = "player.authentication.resume." +
                    BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(context)))
                        .Replace("-", "").ToLowerInvariant();
            }
        }

        public PlayerAuthenticationSession Load()
        {
            string value = PlayerPrefs.GetString(_key, "");
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }
            try
            {
                if (value.Length > 4096)
                {
                    return null;
                }
                Receipt receipt = JsonUtility.FromJson<Receipt>(value);
                return receipt == null || receipt.Version != 1 ? null : new PlayerAuthenticationSession(
                    receipt.Authority, receipt.EnvironmentId, receipt.SubjectId, receipt.ProviderId);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public void Save(PlayerAuthenticationSession session)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }
            PlayerPrefs.SetString(_key, JsonUtility.ToJson(new Receipt
            {
                Version = 1,
                Authority = session.Authority,
                EnvironmentId = session.EnvironmentId,
                SubjectId = session.SubjectId,
                ProviderId = session.ProviderId
            }));
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(_key);
            PlayerPrefs.Save();
        }

        [Serializable]
        private sealed class Receipt
        {
            public int Version;
            public string Authority;
            public string EnvironmentId;
            public string SubjectId;
            public string ProviderId;
        }
    }
}
