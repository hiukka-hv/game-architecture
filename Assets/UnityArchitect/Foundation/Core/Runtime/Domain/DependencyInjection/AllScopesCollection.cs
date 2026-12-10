using System.Collections.Generic;

namespace UnityArchitect.Core.DependencyInjection
{
    internal interface IAllScopesCollection
    {
        IReadOnlyList<object> Items { get; }
    }

    /// <summary>
    /// The resolution key and result of <see cref="ServiceProviderExtensions.GetServicesFromAllScopes{TService}"/>:
    /// a collection gathered from a scope and its parents. Created per request; immutable.
    /// </summary>
    internal sealed class AllScopesCollection<TService> : IAllScopesCollection where TService : class
    {
        private readonly List<object> _items;

        public AllScopesCollection(List<object> items)
        {
            _items = items;
            var typed = new List<TService>(items.Count);
            foreach (object item in items)
            {
                typed.Add((TService)item);
            }

            Typed = typed;
        }

        public IReadOnlyList<object> Items => _items;
        public IReadOnlyList<TService> Typed { get; }
    }
}
