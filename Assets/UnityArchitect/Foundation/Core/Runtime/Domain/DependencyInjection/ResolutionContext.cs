using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.DependencyInjection
{
    internal sealed class ResolutionContext
    {
        private readonly HashSet<Type> _resolving;
        private readonly List<Type> _path;

        public ResolutionContext()
        {
            _resolving = new HashSet<Type>();
            _path = new List<Type>();
        }

        public void Enter(
            Type serviceType)
        {
            if (serviceType == null)
            {
                throw new ArgumentNullException(nameof(serviceType));
            }

            if (!_resolving.Add(serviceType))
            {
                throw new InvalidOperationException(
                    BuildMessage(serviceType));
            }

            _path.Add(serviceType);
        }

        public void Exit(
            Type serviceType)
        {
            if (serviceType == null)
            {
                throw new ArgumentNullException(nameof(serviceType));
            }

            if (_path.Count == 0 ||
                _path[_path.Count - 1] != serviceType)
            {
                throw new InvalidOperationException(
                    "Invalid resolution state.");
            }

            _path.RemoveAt(_path.Count - 1);
            _resolving.Remove(serviceType);
        }

        private string BuildMessage(
            Type repeatedType)
        {
            var names = new string[_path.Count + 1];

            for (var index = 0; index < _path.Count; index++)
            {
                names[index] = _path[index].Name;
            }

            names[names.Length - 1] = repeatedType.Name;

            return $"Circular dependency detected: {string.Join(" -> ", names)}.";
        }
    }
}