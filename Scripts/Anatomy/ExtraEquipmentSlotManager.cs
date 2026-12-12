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

        // Vanilla Body.Rebuild saves the top-level Dynamic parts (every managed part),
        // rebuilds the anatomy through Anatomy.ApplyTo -- which calls UpdateBodyParts on
        // the half-built body -- and only then re-attaches the saved parts. Reconciling
        // inside that window adds a second managed set, so defer until Rebuild returns.
        [ThreadStatic]
        private static int _rebuildDepth;

        internal static void EnterRebuild()
        {
            _rebuildDepth++;
        }

        internal static void ExitRebuild(Body body)
        {
            if (_rebuildDepth > 0)
            {
                _rebuildDepth--;
            }
            if (_rebuildDepth == 0)
            {
                Sync(body);
            }
        }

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
            if (_syncing || _rebuildDepth > 0 || body == null)
            {
                return;
            }

            GameObject owner = body.ParentObject;
            if (!forceOriginalPlayer && (owner == null || !owner.IsOriginalPlayerBody()))
            {
                return;
            }
            if (!QudTweakerFeatureGate.CanRun(QudTweakerOptions.ExtraEquipmentSlotsEnabled))
            {
                return;
            }

            _syncing = true;
            int added = 0;
            int removed = 0;
            bool bodyUpdateNeeded = false;
            try
            {
                BodyPart root = body.GetBody();
                if (root == null)
                {
                    return;
                }

                PersistentBodyExpansion.Reconcile(body, root, ref added, ref removed, ref bodyUpdateNeeded);
                ReconcileCount(body, root, "Floating Nearby", "FloatingNearby", QudTweakerOptions.ExtraFloatingNearby, ref added, ref removed, ref bodyUpdateNeeded);
                ReconcileCount(body, root, "Hand", "Hand", QudTweakerOptions.ExtraHands, ref added, ref removed, ref bodyUpdateNeeded);

                if (QudTweakerOptions.ExtraMissileWeapons > 0 && body.HasPart("Hand"))
                {
                    ReconcileCount(body, root, "Missile Weapon", "MissileWeapon", QudTweakerOptions.ExtraMissileWeapons, ref added, ref removed, ref bodyUpdateNeeded);
                }
                else if (QudTweakerOptions.ExtraMissileWeapons > 0)
                {
                    QudTweakerLog.WarnOnce(
                        "extra-slots-missile-no-hand",
                        "Extra Missile Weapon slots require at least one active Hand; none were added to this body.");
                }
                else
                {
                    ReconcileCount(body, root, "Missile Weapon", "MissileWeapon", 0, ref added, ref removed, ref bodyUpdateNeeded);
                }

            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "extra-slots-sync",
                    "Extra equipment slot synchronization stopped safely. Any completed additions, removals, or inventory transfers were retained.",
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
                            QudTweakerLog.Info("Added " + added + " managed vanilla body part(s).");
                        }
                        if (removed > 0)
                        {
                            QudTweakerLog.Info(
                                "Removed " + removed
                                + " managed vanilla body part(s) after moving their equipment and cybernetics to inventory.");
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

        private static void ReconcileCount(
            Body body,
            BodyPart root,
            string type,
            string managerSuffix,
            int target,
            ref int totalAdded,
            ref int totalRemoved,
            ref bool bodyUpdateNeeded)
        {
            target = Math.Max(0, target);
            string manager = ManagerPrefix + managerSuffix;
            List<BodyPart> existing = new List<BodyPart>();
            body.GetPartsByManager(manager, existing, EvenIfDismembered: true);

            for (int i = existing.Count - 1; i >= target; i--)
            {
                BodyPart candidate = existing[i];
                if (!TryRemoveManagedPart(body, candidate, out int removed))
                {
                    QudTweakerLog.WarnOnce(
                        "extra-slots-remove-" + managerSuffix,
                        "A managed " + type + " could not be removed safely; its body part and any remaining contents were retained.");
                    break;
                }
                totalRemoved += removed;
                bodyUpdateNeeded = true;
            }

            existing.Clear();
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

        internal static void RemoveManagedParts(
            Body body,
            string manager,
            ref int totalRemoved,
            ref bool bodyUpdateNeeded)
        {
            if (body == null || string.IsNullOrEmpty(manager))
            {
                return;
            }

            List<BodyPart> existing = new List<BodyPart>();
            body.GetPartsByManager(manager, existing, EvenIfDismembered: true);
            for (int i = existing.Count - 1; i >= 0; i--)
            {
                if (TryRemoveManagedPart(body, existing[i], out int removed))
                {
                    totalRemoved += removed;
                    bodyUpdateNeeded = true;
                }
                else
                {
                    QudTweakerLog.WarnOnce(
                        "extra-slots-remove-" + manager,
                        "A managed body structure could not be removed safely; its body part and any remaining contents were retained.");
                    break;
                }
            }
        }

        private static bool TryRemoveManagedPart(Body body, BodyPart part, out int removed)
        {
            removed = 0;
            GameObject owner = body?.ParentObject;
            if (part == null || owner?.Inventory == null)
            {
                return false;
            }

            List<BodyPart> subtree = new List<BodyPart>();
            CollectPartTree(part, subtree);

            HashSet<GameObject> implants = new HashSet<GameObject>();
            HashSet<GameObject> equipment = new HashSet<GameObject>();
            for (int i = 0; i < subtree.Count; i++)
            {
                GameObject implant = subtree[i].Cybernetics;
                if (implant != null)
                {
                    implants.Add(implant);
                }

                GameObject equipped = subtree[i].Equipped;
                if (equipped != null && equipped.IsReal && !equipped.IsNatural())
                {
                    equipment.Add(equipped);
                }
            }

            // A single implant or multi-slot item may also reference a slot
            // outside the subtree being removed. Clear every reference to each
            // affected object so the retained anatomy cannot point at an item
            // that has already been returned to inventory.
            List<BodyPart> allParts = new List<BodyPart>();
            CollectAllBodyParts(body, allParts);
            for (int i = 0; i < allParts.Count; i++)
            {
                BodyPart slot = allParts[i];
                if (slot.Cybernetics != null && implants.Contains(slot.Cybernetics))
                {
                    slot.Unimplant(true);
                }
            }

            part.UnequipPartAndChildren(false, owner.Inventory, false);
            for (int i = 0; i < allParts.Count; i++)
            {
                BodyPart slot = allParts[i];
                if (slot.Equipped != null && equipment.Contains(slot.Equipped))
                {
                    slot.Unequip();
                }
            }

            foreach (GameObject implant in implants)
            {
                if (!EnsureInInventory(owner, implant))
                {
                    return false;
                }
            }
            foreach (GameObject equipped in equipment)
            {
                if (!EnsureInInventory(owner, equipped))
                {
                    return false;
                }
            }

            for (int i = 0; i < subtree.Count; i++)
            {
                BodyPart slot = subtree[i];
                GameObject equipped = slot.Equipped;
                if (slot.Cybernetics != null
                    || (equipped != null && equipped.IsReal && !equipped.IsNatural()))
                {
                    return false;
                }
            }

            removed = subtree.Count;
            if (!body.RemovePart(part, false))
            {
                removed = 0;
                return false;
            }
            return true;
        }

        private static bool EnsureInInventory(GameObject owner, GameObject item)
        {
            if (item == null
                || !GameObject.Validate(item)
                || !item.IsReal
                || item.IsNatural())
            {
                return true;
            }
            if (owner.Inventory.Objects.Contains(item))
            {
                return true;
            }
            if (owner.ReceiveObject(item, true, "QudTweaker body slot reduction")
                || owner.Inventory.Objects.Contains(item))
            {
                return true;
            }

            // Match vanilla Unimplant's final inventory transfer, but disable
            // stacking so verification can still follow this exact object.
            owner.Inventory.AddObject(item, owner, true, true, true, null);
            return owner.Inventory.Objects.Contains(item);
        }

        private static void CollectAllBodyParts(Body body, List<BodyPart> parts)
        {
            CollectPartTree(body?.GetBody(), parts);
            if (body?.DismemberedParts == null)
            {
                return;
            }
            for (int i = 0; i < body.DismemberedParts.Count; i++)
            {
                CollectPartTree(body.DismemberedParts[i]?.Part, parts);
            }
        }

        private static void CollectPartTree(BodyPart part, List<BodyPart> parts)
        {
            if (part == null || parts.Contains(part))
            {
                return;
            }
            parts.Add(part);
            if (part.Parts == null)
            {
                return;
            }
            for (int i = 0; i < part.Parts.Count; i++)
            {
                CollectPartTree(part.Parts[i], parts);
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

    [HarmonyPatch(typeof(Body), nameof(Body.Rebuild))]
    internal static class ExtraEquipmentSlotBodyRebuildPatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            ExtraEquipmentSlotManager.EnterRebuild();
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Body __instance, Exception __exception)
        {
            try
            {
                ExtraEquipmentSlotManager.ExitRebuild(__instance);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "extra-slots-post-rebuild",
                    "Could not synchronize extra equipment slots after a body rebuild.",
                    exception);
            }
            return __exception;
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
