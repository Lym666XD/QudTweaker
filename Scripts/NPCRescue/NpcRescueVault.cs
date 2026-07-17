using System;
using System.Collections.Generic;
using HarmonyLib;
using XRL;
using XRL.World;

namespace QudTweaker
{
    internal static class NpcRescueVault
    {
        public const string KeyPrefix = "Lym_QudTweaker.NPCRescue.";

        public static int Count
        {
            get
            {
                int count = 0;
                Dictionary<string, GameObject> objects = GetCache();
                if (objects == null)
                {
                    return 0;
                }
                foreach (string key in objects.Keys)
                {
                    if (key != null && key.StartsWith(KeyPrefix, StringComparison.Ordinal))
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public static List<NpcRescueVaultEntry> Snapshot()
        {
            List<NpcRescueVaultEntry> result = new List<NpcRescueVaultEntry>();
            Dictionary<string, GameObject> objects = GetCache();
            if (objects == null)
            {
                return result;
            }

            foreach (KeyValuePair<string, GameObject> pair in objects)
            {
                if (pair.Key != null
                    && pair.Key.StartsWith(KeyPrefix, StringComparison.Ordinal)
                    && pair.Value != null)
                {
                    result.Add(new NpcRescueVaultEntry(pair.Key, pair.Value));
                }
            }
            return result;
        }

        public static bool TryCapture(
            GameObject obj,
            string reason,
            out string failure)
        {
            failure = null;
            if (obj == null || !NpcRescueEligibility.IsAutomaticCandidate(obj))
            {
                return false;
            }

            bool dying;
            if (!NpcRescueRuntime.TryReadDying(obj, out dying) || !dying)
            {
                return false;
            }

            string id = NpcRescueRuntime.ObjectId(obj);
            if (string.IsNullOrEmpty(id))
            {
                failure = "eligible NPC had no stable object ID";
                return false;
            }

            Dictionary<string, GameObject> cache = GetCache();
            if (cache == null)
            {
                failure = "the native cached-object dictionary was unavailable";
                return false;
            }

            string key = KeyPrefix + id;
            GameObject existing;
            if (cache.TryGetValue(key, out existing))
            {
                if (ReferenceEquals(existing, obj))
                {
                    return true;
                }
                failure = "a different object already occupied rescue key " + key;
                return false;
            }

            Cell originalCell = obj.CurrentCell;
            bool detached = false;
            try
            {
                obj.Physics.TeardownForDestroy(MoveToGraveyard: false, Silent: true);
                detached = true;
                cache.Add(key, obj);

                try
                {
                    QudTweakerLog.Info(
                        "NPC Rescue preserved " + NpcRescueRuntime.DisplayName(obj)
                        + " [" + obj.Blueprint + ", " + id + "] in the native object cache."
                        + (string.IsNullOrEmpty(reason) ? string.Empty : " Death reason: " + reason));
                }
                catch
                {
                }
                return true;
            }
            catch (Exception exception)
            {
                failure = exception.Message;
                try
                {
                    GameObject cached;
                    if (cache.TryGetValue(key, out cached) && ReferenceEquals(cached, obj))
                    {
                        cache.Remove(key);
                    }
                }
                catch
                {
                }

                if (detached && originalCell != null && obj.CurrentCell == null)
                {
                    try
                    {
                        originalCell.AddObject(
                            obj,
                            Forced: true,
                            System: true,
                            IgnoreGravity: true,
                            NoStack: true,
                            Silent: true);
                    }
                    catch (Exception rollbackException)
                    {
                        QudTweakerLog.Error(
                            "NPC Rescue capture failed after teardown, and returning the NPC to its original cell also failed.",
                            new AggregateException(exception, rollbackException));
                    }
                }
                return false;
            }
        }

        public static bool TryTake(
            string key,
            GameObject expected,
            out GameObject obj,
            out string error)
        {
            obj = null;
            error = null;
            Dictionary<string, GameObject> cache = GetCache();
            if (cache == null)
            {
                error = "The native cached-object dictionary is unavailable.";
                return false;
            }

            GameObject current;
            if (!cache.TryGetValue(key, out current))
            {
                error = "That Rescue Vault entry no longer exists.";
                return false;
            }
            if (!ReferenceEquals(current, expected))
            {
                error = "That Rescue Vault entry changed while the menu was open.";
                return false;
            }
            if (!cache.Remove(key))
            {
                error = "The Rescue Vault entry could not be removed for restoration.";
                return false;
            }
            obj = current;
            return true;
        }

        public static bool TryReturn(
            string key,
            GameObject obj,
            out string error)
        {
            error = null;
            Dictionary<string, GameObject> cache = GetCache();
            if (cache == null)
            {
                error = "The native cached-object dictionary is unavailable.";
                return false;
            }

            GameObject current;
            if (cache.TryGetValue(key, out current))
            {
                if (ReferenceEquals(current, obj))
                {
                    return true;
                }
                error = "A different object now occupies the Rescue Vault key.";
                return false;
            }
            cache.Add(key, obj);
            return true;
        }

        private static Dictionary<string, GameObject> GetCache()
        {
            try
            {
                return The.ZoneManager?.CachedObjects;
            }
            catch
            {
                return null;
            }
        }
    }

    [HarmonyPatch(
        typeof(BeforeDestroyObjectEvent),
        nameof(BeforeDestroyObjectEvent.Check),
        new Type[]
        {
            typeof(GameObject), typeof(bool), typeof(bool), typeof(string), typeof(string)
        })]
    internal static class NpcRescueCapturePatch
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(
            GameObject Object,
            bool Obliterate,
            bool Silent,
            string Reason,
            string ThirdPersonReason,
            ref bool __result)
        {
            if (!__result
                || Obliterate
                || !QudTweakerFeatureGate.CanRun(QudTweakerOptions.NPCRescueEnabled))
            {
                return;
            }

            try
            {
                string failure;
                if (NpcRescueVault.TryCapture(Object, Reason, out failure))
                {
                    __result = false;
                }
                else if (!string.IsNullOrEmpty(failure))
                {
                    QudTweakerLog.WarnOnce(
                        "npc-rescue-capture-" + NpcRescueRuntime.ObjectId(Object),
                        "NPC Rescue failed open for " + NpcRescueRuntime.DisplayName(Object)
                        + "; the original destruction will continue: " + failure);
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "npc-rescue-capture-unexpected",
                    "NPC Rescue capture failed open; the original destruction will continue.",
                    exception);
            }
        }
    }
}
