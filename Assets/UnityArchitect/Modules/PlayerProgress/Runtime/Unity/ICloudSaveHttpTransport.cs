using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    internal interface ICloudSaveHttpTransport
    {
        Task<UnityCloudSaveHttpTransport.Response> GetAsync(
            Uri uri,
            string accessToken,
            string environmentId,
            int maximumBytes,
            TimeSpan timeout,
            CancellationToken cancellationToken);
    }
}
