using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace QudTweaker
{
    internal static class QudTweakerLog
    {
        private static readonly object Sync = new object();
        private static readonly HashSet<string> OnceKeys = new HashSet<string>(StringComparer.Ordinal);
        private static bool _sessionStarted;

        public static void StartSession(string reason)
        {
            lock (Sync)
            {
                if (_sessionStarted)
                {
                    return;
                }
                _sessionStarted = true;
                WriteLine("INFO", "---- session started: " + (reason ?? "unknown") + " ----", null);
            }
        }

        public static void Info(string message)
        {
            Write("INFO", message, null);
        }

        public static void Warn(string message)
        {
            Write("WARN", message, null);
        }

        public static void WarnOnce(string key, string message, Exception exception = null)
        {
            lock (Sync)
            {
                if (!OnceKeys.Add(key ?? message ?? string.Empty))
                {
                    return;
                }
            }
            Write("WARN", message, exception);
        }

        public static void Error(string message, Exception exception = null)
        {
            Write("ERROR", message, exception);
        }

        private static void Write(string level, string message, Exception exception)
        {
            lock (Sync)
            {
                WriteLine(level, message, exception);
            }
        }

        private static void WriteLine(string level, string message, Exception exception)
        {
            string line = DateTime.UtcNow.ToString("o") + " [" + level + "] " + (message ?? string.Empty);
            if (exception != null)
            {
                line += Environment.NewLine + exception;
            }

            try
            {
                QudTweakerPaths.EnsureDirectories();
                File.AppendAllText(QudTweakerPaths.LogFile, line + Environment.NewLine, new UTF8Encoding(false));
            }
            catch
            {
            }

            try
            {
                if (level == "ERROR")
                {
                    UnityEngine.Debug.LogError("QudTweaker: " + line);
                }
                else if (level == "WARN")
                {
                    UnityEngine.Debug.LogWarning("QudTweaker: " + line);
                }
                else
                {
                    UnityEngine.Debug.Log("QudTweaker: " + line);
                }
            }
            catch
            {
            }
        }
    }
}
