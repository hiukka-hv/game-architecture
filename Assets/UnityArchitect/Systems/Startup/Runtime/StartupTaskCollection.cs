using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Startup
{
    public sealed class StartupTaskCollection
    {
        private readonly List<IStartupTask> _tasks;

        private bool _built;

        public StartupTaskCollection()
        {
            _tasks =
                new List<IStartupTask>();
        }

        public StartupTaskCollection Add(
            IStartupTask task)
        {
            if (_built)
            {
                throw new InvalidOperationException(
                    "Startup task collection has already been built.");
            }

            if (task == null)
            {
                throw new ArgumentNullException(
                    nameof(task));
            }

            if (_tasks.Contains(task))
            {
                throw new InvalidOperationException(
                    $"Startup task instance '{task.GetType().FullName}' " +
                    "is already registered.");
            }

            _tasks.Add(
                task);

            return this;
        }

        public IReadOnlyList<IStartupTask> Build()
        {
            if (_built)
            {
                throw new InvalidOperationException(
                    "Startup task collection has already been built.");
            }

            _built = true;

            List<IStartupTask> tasks =
                new List<IStartupTask>(
                    _tasks);

            tasks.Sort(
                CompareTasks);

            return tasks;
        }

        private static int CompareTasks(
            IStartupTask left,
            IStartupTask right)
        {
            int orderComparison =
                left.Order.CompareTo(
                    right.Order);

            if (orderComparison != 0)
            {
                return orderComparison;
            }

            return string.Compare(
                left.GetType().FullName,
                right.GetType().FullName,
                StringComparison.Ordinal);
        }
    }
}
