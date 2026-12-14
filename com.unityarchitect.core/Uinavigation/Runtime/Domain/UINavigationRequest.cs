
namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// A navigation request: route and optional payload.
    /// </summary>
    public readonly struct UINavigationRequest
    {
        public string Route { get; }
        public object Payload { get; }

        public UINavigationRequest(string route, object payload = null)
        {
            Route = UINavigationRoute.Require(route);
            Payload = payload;
        }
    }
}
