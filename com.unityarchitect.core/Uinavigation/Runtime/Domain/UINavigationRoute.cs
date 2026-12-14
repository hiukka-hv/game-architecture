using System;

namespace UnityArchitect.Systems.UINavigation
{
    internal static class UINavigationRoute
    {
        public static string Require(string route)
        {
            if (string.IsNullOrWhiteSpace(route))
            {
                throw new ArgumentException("Navigation route cannot be null, empty, or whitespace.", nameof(route));
            }

            if (char.IsWhiteSpace(route[0]) ||
                char.IsWhiteSpace(route[route.Length - 1]))
            {
                throw new ArgumentException("Navigation route cannot start or end with whitespace.", nameof(route));
            }

            return route;
        }
    }
}
