using Unity.Services.CloudCode.Core;

namespace Game.Server.PlayerProgress
{
    public sealed class PlayerProgressLookupModule
    {
        // One connection pool per module process; requests own their messages, streams and deadlines.
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        [CloudCodeFunction("Lookup")]
        public async Task<PlayerProgressLookupResponse> Lookup(IExecutionContext context, string playerId)
        {
            try
            {
                PlayerProgressLookupPolicy.RequireIdentifier(context.ServiceToken, 16384);
                CloudSaveLookupTransport transport = new CloudSaveLookupTransport(Client);
                PlayerProgressLookupService service = new PlayerProgressLookupService(
                    (path, bytes, timeout, token) =>
                        transport.GetAsync(path, context.ServiceToken, bytes, timeout, token));
                return await service.LookupAsync(context.ProjectId, context.EnvironmentId,
                    PlayerProgressLookupPolicy.RequireIdentifier(context.PlayerId), playerId);
            }
            catch (Exception)
            {
                throw new InvalidOperationException("QA lookup is unavailable or the caller is not authorized.");
            }
        }
    }
}
