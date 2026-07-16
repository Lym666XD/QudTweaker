using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using XRL;
using XRL.UI;
using XRL.World;

namespace QudTweaker
{
    [HasCallAfterGameLoaded]
    internal static class QudTweakerBootstrap
    {
        private static bool _initialized;
        private static bool _initializing;

        [CallAfterGameLoaded]
        public static void OnGameLoaded()
        {
            EnsureInitialized("game loaded");
        }

        public static void EnsureInitialized(string reason)
        {
            if (_initializing)
            {
                return;
            }

            _initializing = true;
            try
            {
                QudTweakerPaths.EnsureDirectories();
                QudTweakerLog.StartSession(reason);
                QudTweakerConfig.EnsureLoaded();

                if (!_initialized)
                {
                    LogAssemblyIdentity();
                    QudTweakerCompatibility.RunStartupCheck();
                    _initialized = true;
                }

                ShowNormalizedProbabilityNoticeOnce();

                if (QudTweakerOptions.MasterEnabled)
                {
                    InvokeOptional("QudTweaker.PropertyCrimeTweaks", "OnGameLoaded");
                    InvokeOptional("QudTweaker.HybridGenotypeTweaks", "OnGameLoaded");
                    InvokeOptional("QudTweaker.ExtraEquipmentSlotManager", "OnGameLoaded");
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.Error("Bootstrap failed; gameplay patches remain fail-closed until their gates are ready.", exception);
            }
            finally
            {
                _initializing = false;
            }
        }

        private static bool _normalizationNoticeShown;

        private static void ShowNormalizedProbabilityNoticeOnce()
        {
            if (_normalizationNoticeShown
                || !QudTweakerFeatureGate.CanRun(QudTweakerOptions.GarbageEnabled))
            {
                return;
            }
            QudTweakerGarbageProbabilities probabilities = QudTweakerOptions.GarbageProbabilities;
            if (!probabilities.Normalized)
            {
                return;
            }
            _normalizationNoticeShown = true;
            Popup.Show(
                "QudTweaker normalized ScrapChance and JunkChance because their sum exceeds 1."
                + Environment.NewLine + "Raw Scrap=" + probabilities.RawScrap.ToString("0.####")
                + ", Junk=" + probabilities.RawJunk.ToString("0.####")
                + Environment.NewLine + "Effective Scrap=" + probabilities.Scrap.ToString("0.####")
                + ", Junk=" + probabilities.Junk.ToString("0.####")
                + ", Nothing=0. See QudTweaker.log for details.");
        }

        private static void LogAssemblyIdentity()
        {
            try
            {
                Assembly assembly = typeof(GameObject).Assembly;
                string location = assembly.Location;
                string hash = "unavailable";
                if (!string.IsNullOrEmpty(location) && File.Exists(location))
                {
                    using (SHA256 sha = SHA256.Create())
                    using (FileStream stream = File.OpenRead(location))
                    {
                        hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
                    }
                }
                QudTweakerLog.Info("Game assembly=" + assembly.FullName + "; sha256=" + hash + "; config=" + QudTweakerConfig.FilePath);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce("assembly-identity", "Could not record the game assembly fingerprint.", exception);
            }
        }

        private static void InvokeOptional(string typeName, string methodName)
        {
            try
            {
                Type type = typeof(QudTweakerBootstrap).Assembly.GetType(typeName, throwOnError: false);
                MethodInfo method = type == null ? null : type.GetMethod(methodName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                method?.Invoke(null, null);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce("bootstrap-" + typeName + "-" + methodName, "Optional startup action failed: " + typeName + "." + methodName, exception);
            }
        }
    }
}
