using System;
using System.IO;
using XRL;

namespace QudTweaker
{
    internal static class QudTweakerPaths
    {
        public const string ModId = "Lym_QudTweaker";
        public const string ModTitle = "QudTweaker";

        private static string _modDirectory;

        public static string ModDirectory
        {
            get
            {
                if (string.IsNullOrEmpty(_modDirectory))
                {
                    _modDirectory = ResolveModDirectory();
                }
                return _modDirectory;
            }
        }

        public static string RuntimeDirectory => DataManager.LocalPath("QudTweaker");
        public static string LogsDirectory => Path.Combine(RuntimeDirectory, "logs");
        public static string StateDirectory => Path.Combine(RuntimeDirectory, "state");
        public static string ConfigFile => Path.Combine(RuntimeDirectory, "GlobalConfig.json");
        public static string PackagedConfigFile => Path.Combine(ModDirectory, "Config", "GlobalConfig.json");
        public static string LogFile => Path.Combine(LogsDirectory, "QudTweaker.log");
        public static string HybridGrantStateFile => Path.Combine(StateDirectory, "hybrid-grants.json");
        public static string AppearanceBaselineStateFile => Path.Combine(StateDirectory, "appearance-baselines.json");

        public static void EnsureDirectories()
        {
            Directory.CreateDirectory(RuntimeDirectory);
            Directory.CreateDirectory(LogsDirectory);
            Directory.CreateDirectory(StateDirectory);
        }

        private static string ResolveModDirectory()
        {
            try
            {
                ModInfo info = ModManager.GetMod(ModId) ?? ModManager.GetMod(typeof(QudTweakerPaths).Assembly);
                if (info != null && !string.IsNullOrEmpty(info.Path))
                {
                    return info.Path;
                }
            }
            catch
            {
            }

            try
            {
                string location = typeof(QudTweakerPaths).Assembly.Location;
                if (!string.IsNullOrEmpty(location))
                {
                    string directory = Path.GetDirectoryName(location);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        return directory;
                    }
                }
            }
            catch
            {
            }

            return Environment.CurrentDirectory;
        }
    }
}
