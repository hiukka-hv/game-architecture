using System;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace UnityArchitect.Core.DependencyInjection
{
    internal sealed class ConstructorActivator
    {
        public object Activate(
            ConstructorInfo constructor,
            object[] arguments)
        {
            if (constructor == null)
            {
                throw new ArgumentNullException(nameof(constructor));
            }

            if (arguments == null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }

            try
            {
                return constructor.Invoke(arguments);
            }
            catch (TargetInvocationException exception)
            {
                if (exception.InnerException == null)
                {
                    throw;
                }

                ExceptionDispatchInfo
                    .Capture(exception.InnerException)
                    .Throw();

                throw;
            }
        }
    }
}