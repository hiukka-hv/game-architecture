using System;
using System.Collections.Generic;
using Game.Persistent;
using UnityEditor;

namespace Game.Editor
{
    internal sealed class PlayerProgressEditorLookupRegistry : IDisposable
    {
        private readonly List<IPlayerProgressEditorLookupProvider> _providers =
            new List<IPlayerProgressEditorLookupProvider>();

        internal PlayerProgressEditorLookupRegistry()
        {
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IPlayerProgressEditorLookupProvider>())
            {
                if (type.IsPublic && !type.IsAbstract && !type.ContainsGenericParameters &&
                    type.GetConstructor(Type.EmptyTypes) != null)
                {
                    _providers.Add((IPlayerProgressEditorLookupProvider)Activator.CreateInstance(type));
                }
            }
        }

        internal PlayerProgressEditorLookupRegistry(IEnumerable<IPlayerProgressEditorLookupProvider> providers)
        {
            _providers.AddRange(providers ?? throw new ArgumentNullException(nameof(providers)));
        }

        internal IPlayerProgressEditorLookupProvider Resolve(PlayerProgressCloudConfig cloud)
        {
            IPlayerProgressEditorLookupProvider selected = null;
            if (cloud == null)
            {
                return null;
            }
            foreach (IPlayerProgressEditorLookupProvider provider in _providers)
            {
                if (provider.Supports(cloud))
                {
                    if (selected != null)
                    {
                        throw new InvalidOperationException("Multiple lookup adapters support this cloud. " +
                            "Keep one explicit lookup adapter per cloud configuration.");
                    }
                    selected = provider;
                }
            }
            return selected;
        }

        public void Dispose()
        {
            List<Exception> errors = new List<Exception>();
            foreach (IPlayerProgressEditorLookupProvider provider in _providers)
            {
                try
                {
                    provider.Dispose();
                }
                catch (Exception error)
                {
                    errors.Add(error);
                }
            }
            _providers.Clear();
            if (errors.Count != 0)
            {
                throw new AggregateException(errors);
            }
        }
    }
}
