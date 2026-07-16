using System;
using System.Collections.Generic;
using HarmonyLib;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;

namespace QudTweaker
{
    [HarmonyPatch(
        typeof(AIHelpBroadcastEvent),
        nameof(AIHelpBroadcastEvent.Send),
        new Type[]
        {
            typeof(GameObject),
            typeof(GameObject),
            typeof(GameObject),
            typeof(string),
            typeof(int),
            typeof(float),
            typeof(HelpCause)
        })]
    internal static class PropertyCrimeBroadcastPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(GameObject Target, HelpCause Cause)
        {
            try
            {
                if (QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.PropertyCrimeEnabled, Target)
                    && (Cause == HelpCause.Theft || Cause == HelpCause.Trespass))
                {
                    return false;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "property-crime-broadcast",
                    "Property-crime broadcast suppression failed open; the original broadcast will run.",
                    exception);
            }
            return true;
        }
    }

    [HarmonyPatch(
        typeof(TakenEvent),
        nameof(TakenEvent.Send),
        new Type[] { typeof(GameObject), typeof(GameObject), typeof(string) })]
    internal static class PropertyCrimeTakenPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameObject Item, GameObject Actor)
        {
            try
            {
                if (QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.PropertyCrimeEnabled, Actor))
                {
                    bool held = Item != null
                        && (Item.InInventory == Actor || Item.Equipped == Actor || Item.Implantee == Actor);
                    if (held)
                    {
                        PropertyCrimeTweaks.ClearAcquiredItem(Item);
                    }
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "property-crime-taken",
                    "The acquired item could not be made ownerless; the original item state was preserved where possible.",
                    exception);
            }
        }
    }

    [HarmonyPatch(
        typeof(EquippedEvent),
        nameof(EquippedEvent.Send),
        new Type[] { typeof(GameObject), typeof(GameObject), typeof(BodyPart) })]
    internal static class PropertyCrimeEquippedPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameObject Actor, GameObject Item)
        {
            try
            {
                if (QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.PropertyCrimeEnabled, Actor)
                    && Item != null
                    && Item.Equipped == Actor)
                {
                    PropertyCrimeTweaks.ClearAcquiredItem(Item);
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "property-crime-equipped",
                    "The directly equipped item could not be made ownerless; its acquired state was otherwise preserved.",
                    exception);
            }
        }
    }

    internal static class PropertyCrimeTweaks
    {
        private static bool _lastEnabled;
        private static GameObject _lastScannedOriginalBody;

        public static void OnGameLoaded()
        {
            if (!QudTweakerFeatureGate.CanRun(QudTweakerOptions.PropertyCrimeEnabled))
            {
                _lastEnabled = false;
                _lastScannedOriginalBody = null;
                return;
            }

            _lastEnabled = true;

            GameObject player = The.Player;
            if (player == null || !player.IsOriginalPlayerBody())
            {
                return;
            }

            HashSet<GameObject> visited = new HashSet<GameObject>();
            List<GameObject> carried = player.GetInventoryDirectAndEquipment();
            for (int i = 0; i < carried.Count; i++)
            {
                ClearAcquiredItem(carried[i], visited);
            }

            Body body = player.Body;
            if (body != null)
            {
                List<GameObject> implants = body.GetInstalledCybernetics();
                for (int i = 0; i < implants.Count; i++)
                {
                    ClearAcquiredItem(implants[i], visited);
                }
            }
            _lastScannedOriginalBody = player;
        }

        internal static void CheckEnableTransition()
        {
            bool enabled = QudTweakerFeatureGate.CanRun(QudTweakerOptions.PropertyCrimeEnabled);
            GameObject player = The.Player;
            if (enabled && (!_lastEnabled
                || (player?.IsOriginalPlayerBody() == true && player != _lastScannedOriginalBody)))
            {
                OnGameLoaded();
            }
            _lastEnabled = enabled;
            if (!enabled)
            {
                _lastScannedOriginalBody = null;
            }
        }

        internal static void ClearAcquiredItem(GameObject item)
        {
            ClearAcquiredItem(item, new HashSet<GameObject>());
        }

        private static void ClearAcquiredItem(GameObject item, HashSet<GameObject> visited)
        {
            if (item == null || !GameObject.Validate(item) || !visited.Add(item))
            {
                return;
            }

            Physics physics = item.Physics;
            string originalOwner = physics?.Owner;
            if (physics != null && !string.IsNullOrEmpty(originalOwner))
            {
                physics.Owner = null;
            }
            item.RemoveIntProperty("_stock");

            // A stolen container may contain nested objects carrying the same owner.
            // Do not erase unrelated owners or player-storage markers.
            if (string.IsNullOrEmpty(originalOwner))
            {
                return;
            }

            Inventory inventory = item.GetPart<Inventory>();
            if (inventory == null)
            {
                return;
            }
            List<GameObject> contents = inventory.GetObjectsDirect();
            for (int i = 0; i < contents.Count; i++)
            {
                GameObject child = contents[i];
                if (child?.Physics != null && child.Physics.Owner == originalOwner)
                {
                    ClearAcquiredItem(child, visited);
                }
            }
        }
    }

    [HarmonyPatch(typeof(XRLCore), nameof(XRLCore.PlayerTurn))]
    internal static class PropertyCrimeEnableTransitionPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                PropertyCrimeTweaks.CheckEnableTransition();
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "property-crime-transition",
                    "Could not run the one-time inventory ownership scan after enabling the feature.",
                    exception);
            }
        }
    }
}
