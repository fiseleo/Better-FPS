using System;
using System.Collections.Generic;
using Colossal.Logging;

namespace BetterFPS.Infrastructure
{
    public static class ModDiagnostics
    {
        private static readonly ILog Log = LogManager.GetLogger("BetterFPS").SetShowsErrorsInUI(false);

        public static void Info(string message)
        {
            Log.Info(message);
        }

        public static void Warn(string message)
        {
            Log.Warn(message);
        }

        public static void Error(string message, Exception ex = null)
        {
            if (ex != null)
                Log.Error(ex, message);
            else
                Log.Error(message);
        }
    }
}
