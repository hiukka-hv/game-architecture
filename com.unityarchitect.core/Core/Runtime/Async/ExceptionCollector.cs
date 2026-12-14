using System;
using System.Collections.Generic;

namespace UnityArchitect.Core.Async
{
    /// <summary>
    /// Collects the failures of a cleanup or rollback sequence so every step still runs and the caller can throw one
    /// <see cref="AggregateException"/> afterwards. Stateless; the list is owned by the caller's local variable.
    /// </summary>
    public static class ExceptionCollector
    {
        /// <summary>Adds the exception, creating the list on first use.</summary>
        public static void AddException(ref List<Exception> exceptions, Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }
    }
}
