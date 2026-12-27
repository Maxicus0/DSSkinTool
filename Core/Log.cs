using System.Collections.Generic;

namespace SkinTool
{
    static class Log
    {
        static readonly HashSet<string> warned = new();

        /// <summary>Each distinct message once, so a fault that repeats every frame cannot flood the log.</summary>
        public static void Warn(string message)
        {
            if (warned.Add(message)) Plugin.Logger.LogWarning(message);
        }

        /// <summary>After files change, their warnings may be shown again.</summary>
        public static void Reset() => warned.Clear();
    }
}
