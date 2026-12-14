using System;

namespace UnityArchitect.GameFlow
{
    internal static class GameFlowDiagnosticError
    {
        public static string Message(Exception exception)
        {
            if (exception == null)
            {
                return string.Empty;
            }

            try
            {
                return exception.Message ?? string.Empty;
            }
            catch (Exception)
            {
                return exception.GetType().Name;
            }
        }

        public static string Step(Exception exception)
        {
            return exception == null ? string.Empty : exception.GetType().Name + ": " + Message(exception);
        }

        public static string Run(Exception exception)
        {
            if (exception == null)
            {
                return string.Empty;
            }

            try
            {
                return exception.ToString() ?? Step(exception);
            }
            catch (Exception)
            {
                return Step(exception);
            }
        }
    }
}
