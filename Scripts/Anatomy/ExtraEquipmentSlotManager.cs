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
    internal static class ExtraEquipmentSlotManager
    {
        public const string ManagerPrefix = "QudTweaker:ExtraEquipmentSlots:v1:";

        [ThreadStatic]
        private static bool _syncing;

        private static bool _lastEnabled;
        private static int _lastHands = -1;
        private static int _lastMissileWeapons = -1;
        private static int _lastFloatingNearby = -1;
        private static int _lastCompleteHeads = -1;
        private static int _lastCompleteArmPairs = -1;
        private static int _lastFeetPairs = -1;
        private static int _lastImplantableBacks = -1;
        private static int _lastImplantableFaces = -1;

        public static void OnGameLoaded()
        {
            Sync(The.Player?.Body);
            RememberOptions();
        }

        public static void CheckOptionTransition()
        {
            bool enabled = QudTweakerFeatureGate.CanRun(QudTweakerOptions.ExtraEquipmentSlotsEnabled);
            int hands = QudTweakerOptions.ExtraHands;
            int missileWeapons = QudTweakerOptions.ExtraMissileWeapons;
            int floatingNearby = QudTweakerOptions.ExtraFloatingNearby;
            int completeHeads = QudTweakerOptions.ExtraCompleteHeads;
            int completeArmPairs = QudTweakerOptions.ExtraCompleteArmPairs;
            int feetPairs = QudTweakerOptions.ExtraFeetPairs;
            int implantableBacks = QudTweakerOptions.ExtraImplantableBacks;
            int implantableFaces = QudTweakerOptions.ExtraImplantableFaces;
            if (enabled && (!_lastEnabled
                || hands != _lastHands
                || missileWeapons != _lastMissileWeapons
                || floatingNearby != _lastFloatingNearby
                || completeHeads != _lastCompleteHeads
                || completeArmPairs != _lastCompleteArmPairs
                || feetPairs != _lastFeetPairs
                || implantableBacks != _lastImplantableBacks
                || implantableFaces != _lastImplantableFaces))
            {
                Sync(The.Player?.Body);
            }
            _lastEnabled = enabled;
            _lastHands = hands;
            _lastMissileWeapons = missileWeapons;
            _lastFloatingNearby = floatingNearby;
            _lastCompleteHeads = completeHeads;
            _lastCompleteArmPairs = completeArmPairs;
            _lastFeetPairs = feetPairs;
            _lastImplantableBacks = implantableBacks;
            _lastImplantableFaces = implantableFaces;
        }

        public static void Sync(Body body, bool forceOriginalPlayer = false)
        {
            if (_syncing
                || body == null
                || !QudTweakerFeatureGate.CanRun(QudTweakerOptions.ExtraEquipmentSlotsEnabled))
            {
                return;
            }

            GameObject owner = body.ParentObject;
            if (!forceOriginalPlayer && (owner == null || !owner.IsOriginalPlayerBody()))
            {
                return;
            }

            _syncing = true;
            int added = 0;
            bool bodyUpdateNeeded = false;
            try
            {
                BodyPart root = body.GetBody();
                if (root == null)
                {
                    return;
                }

                PersistentBodyExpansion.Ensure(body, root, ref added, ref bodyUpdateNeeded);
                EnsureCount(body, root, "Floating Nearby", "FloatingNearby", QudTweakerOptions.ExtraFloatingNearby, ref added, ref bodyUpdateNeeded);
                EnsureCount(body, root, "Hand", "Hand", QudTweakerOptions.ExtraHands, ref added, ref bodyUpdateNeeded);

                if (QudTweakerOptions.ExtraMissileWeapons > 0 && body.HasPart("Hand"))
                {
                    EnsureCount(body, root, "Missile Weapon", "MissileWeapon", QudTweakerOptions.ExtraMissileWeapons, ref added, ref bodyUpdateNeeded);
                }
                else if (QudTweakerOptions.ExtraMissileWeapons > 0)
                {
                    QudTweakerLog.WarnOnce(
                        "extra-slots-missile-no-hand",
                        "Extra Missile Weapon slots require at least one active Hand; none were added to this body.");
                }

            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "extra-slots-sync",
                    "Extra equipment slot synchronization failed open; existing body parts were not removed.",
                    exception);
            }
            finally
            {
                if (bodyUpdateNeeded)
                {
                    try
                    {
                        body.UpdateBodyParts();
                        body.RecalculateArmor();
                        owner?.WantToReequip();
                        if (added > 0)
                        {
                            QudTweakerLog.Info("Added " + added + " persistent vanilla body part(s). Existing managed parts are never removed.");
                        }
                    }
                    catch (Exception exception)
                    {
                        QudTweakerLog.WarnOnce(
                            "extra-slots-post-add-update",
                            "Body parts may have changed, but the post-add body cache or armor refresh failed.",
                            exception);
                    }
                }
                _syncing = false;
            }
        }

        private static void EnsureCount(
            Body body,
            BodyPart root,
            string type,
            string managerSuffix,
            int target,
            ref int totalAdded,
            ref bool bodyUpdateNeeded)
        {
            target = Math.Max(0, target);
            string manager = ManagerPrefix + managerSuffix;
            List<BodyPart> existing = new List<BodyPart>();
            body.GetPartsByManager(manager, existing, EvenIfDismembered: true);
            int missing = target - existing.Count;
            for (int i = 0; i < missing; i++)
            {
                bodyUpdateNeeded = true;
                BodyPart added = root.AddPartAt(
                    Base: type,
                    Manager: manager,
                    Dynamic: true,
                    InsertAfter: type,
                    OrInsertBefore: (string)null,
                    DoUpdate: false);
                if (added != null)
                {
                    added.Name = "extra " + type.ToLowerInvariant();
                    totalAdded++;
                }
            }
        }

        private static void RememberOptions()
        {
            _lastEnabled = QudTweakerFeatureGate.CanRun(QudTweakerOptions.ExtraEquipmentSlotsEnabled);
            _lastHands = QudTweakerOptions.ExtraHands;
            _lastMissileWeapons = QudTweakerOptions.ExtraMissileWeapons;
            _lastFloatingNearby = QudTweakerOptions.ExtraFloatingNearby;
            _lastCompleteHeads = QudTweakerOptions.ExtraCompleteHeads;
            _lastCompleteArmPairs = QudTweakerOptions.ExtraCompleteArmPairs;
            _lastFeetPairs = QudTweakerOptions.ExtraFeetPairs;
            _lastImplantableBacks = QudTweakerOptions.ExtraImplantableBacks;
            _lastImplantableFaces = QudTweakerOptions.ExtraImplantableFaces;
        }
    }

    [HarmonyPatch(typeof(XRLCore), nameof(XRLCore.PlayerTurn))]
    internal static class ExtraEquipmentSlotOptionTransitionPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                ExtraEquipmentSlotManager.CheckOptionTransition();
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "extra-slots-option-transition",
                    "Could not synchronize extra equipment slots after an option change.",
                    exception);
            }
        }
    }

    [HarmonyPatch(typeof(Body), nameof(Body.UpdateBodyParts), new Type[] { typeof(int) })]
    internal static class ExtraEquipmentSlotBodyUpdatePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Body __instance)
        {
            ExtraEquipmentSlotManager.Sync(__instance);
        }
    }

    [PlayerMutator]
    internal sealed class QudTweakerExtraEquipmentSlotPlayerMutator : IPlayerMutator
    {
        public void mutate(GameObject player)
        {
            ExtraEquipmentSlotManager.Sync(player?.Body, forceOriginalPlayer: true);
        }
    }
}
