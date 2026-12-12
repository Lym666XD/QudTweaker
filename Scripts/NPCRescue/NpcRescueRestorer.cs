using System;
using System.Collections.Generic;
using XRL;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    internal static class NpcRescueRestorer
    {
        public static NpcRescueOperationResult RestoreVault(NpcRescueVaultEntry entry)
        {
            if (entry == null || entry.Object == null)
            {
                return NpcRescueOperationResult.Failed("That Rescue Vault entry is unavailable.");
            }

            Cell destination;
            string error;
            if (!TryGetDestination(out destination, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            GameObject obj = entry.Object;
            if (!TryRejectDuplicate(obj, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            NpcRescueUniqueStateSnapshot unique;
            if (!NpcRescueUniqueStateSnapshot.TryForExactObject(obj, out unique, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            GameObject taken;
            if (!NpcRescueVault.TryTake(entry.Key, obj, out taken, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            try
            {
                PrepareExactObject(taken);
                if (!unique.TryApplyAlive(taken, out error))
                {
                    throw new InvalidOperationException(error);
                }
                Place(taken, destination);
                TryMakeActive(taken);

                string message = "Restored the preserved original NPC "
                    + NpcRescueRuntime.DisplayName(taken)
                    + " beside you. Its object ID and runtime state were retained. "
                    + "Equipment and inventory dropped at death were not returned, and quest state was not rolled back.";
                QudTweakerLog.Info(
                    "NPC Rescue restored Vault object " + NpcRescueRuntime.ObjectId(taken)
                    + " [" + taken.Blueprint + "].");
                return NpcRescueOperationResult.Succeeded(message);
            }
            catch (Exception exception)
            {
                return RollBackToVault(entry.Key, taken, unique, exception);
            }
        }

        public static NpcRescueOperationResult RestoreGraveyard(
            NpcRescueGraveyardEntry entry)
        {
            if (entry == null || entry.Graveyard == null || entry.Object == null)
            {
                return NpcRescueOperationResult.Failed("That graveyard entry is unavailable.");
            }

            Cell destination;
            string error;
            if (!TryGetDestination(out destination, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            GameObject obj = entry.Object;
            if (NpcRescueEligibility.ReactsToDestruction(obj))
            {
                return NpcRescueOperationResult.Failed(
                    NpcRescueRuntime.DisplayName(obj)
                    + " already reacted to being destroyed (for example a pet that respawns on its own); restoring it would duplicate it.");
            }
            if (!TryRejectDuplicate(obj, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            NpcRescueUniqueStateSnapshot unique;
            if (!NpcRescueUniqueStateSnapshot.TryForExactObject(obj, out unique, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            bool removed;
            try
            {
                ICollection<GameObject> graveyardObjects = NpcRescueGraveyardAccess.Objects(entry.Graveyard);
                removed = graveyardObjects != null
                    && graveyardObjects.Remove(obj);
            }
            catch (Exception exception)
            {
                return NpcRescueOperationResult.Failed(
                    "The NPC could not be removed from the graveyard: " + exception.Message);
            }
            if (!removed)
            {
                return NpcRescueOperationResult.Failed(
                    "That NPC is no longer present in the selected graveyard.");
            }

            obj.Flags &= ~GameObject.FLAG_GRAVEYARD;
            try
            {
                PrepareExactObject(obj);
                if (!unique.TryApplyAlive(obj, out error))
                {
                    throw new InvalidOperationException(error);
                }
                Place(obj, destination);
                TryMakeActive(obj);

                string message = "Recovered the original graveyard object "
                    + NpcRescueRuntime.DisplayName(obj)
                    + " beside you. This NPC had already completed the vanilla destroy path; inspect it before saving. "
                    + "Dropped gear and quest state were not restored.";
                QudTweakerLog.Info(
                    "NPC Rescue recovered graveyard object " + NpcRescueRuntime.ObjectId(obj)
                    + " [" + obj.Blueprint + "] from " + entry.Location + ".");
                return NpcRescueOperationResult.Succeeded(message);
            }
            catch (Exception exception)
            {
                return RollBackToGraveyard(entry.Graveyard, obj, unique, exception);
            }
        }

        public static NpcRescueOperationResult RecallLiving(NpcRescueLivingEntry entry)
        {
            if (entry == null || entry.Object == null || entry.Object.CurrentCell == null)
            {
                return NpcRescueOperationResult.Failed(
                    "That living NPC is no longer in a loaded or cached zone.");
            }

            Cell destination;
            string error;
            if (!TryGetDestination(out destination, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            GameObject obj = entry.Object;
            try
            {
                bool moved = ReferenceEquals(obj.CurrentCell, destination)
                    || obj.TeleportTo(
                        destination,
                        energyCost: 0,
                        ignoreCombat: true,
                        ignoreGravity: false,
                        forced: true,
                        UsePopups: false,
                        leaveVerb: "disappear",
                        arriveVerb: "appear");
                if (!moved || !ReferenceEquals(obj.CurrentCell, destination))
                {
                    return NpcRescueOperationResult.Failed(
                        "The original NPC refused or failed the recall and remains at "
                        + NpcRescueRuntime.DescribeLocation(obj) + ".");
                }
                TryMakeActive(obj);
                QudTweakerLog.Info(
                    "NPC Rescue recalled living object " + NpcRescueRuntime.ObjectId(obj)
                    + " [" + obj.Blueprint + "] from " + entry.Location + ".");
                return NpcRescueOperationResult.Succeeded(
                    "Recalled the existing original NPC " + NpcRescueRuntime.DisplayName(obj)
                    + " beside you. No duplicate was created, and hostility was not changed.");
            }
            catch (Exception exception)
            {
                QudTweakerLog.Warn(
                    "NPC Rescue living recall failed for " + NpcRescueRuntime.ObjectId(obj)
                    + ": " + exception);
                return NpcRescueOperationResult.Failed(
                    "The recall stopped after an error. Current location: "
                    + NpcRescueRuntime.DescribeLocation(obj)
                    + ". Error: " + exception.Message);
            }
        }

        public static NpcRescueOperationResult RebuildFromCorpse(
            NpcRescueCorpseEntry entry)
        {
            if (entry == null || entry.Corpse == null || !NpcRescueRuntime.IsValid(entry.Corpse))
            {
                return NpcRescueOperationResult.Failed("That corpse evidence is no longer available.");
            }

            string sourceId = entry.Corpse.GetStringProperty("SourceID", null);
            string sourceBlueprint = entry.Corpse.GetStringProperty("SourceBlueprint", null);
            string creatureName = entry.Corpse.GetStringProperty("CreatureName", null);
            if (string.IsNullOrEmpty(sourceBlueprint))
            {
                return NpcRescueOperationResult.Failed(
                    "This corpse does not retain a SourceBlueprint, so it cannot be rebuilt safely.");
            }

            string duplicateSource;
            if (!string.IsNullOrEmpty(sourceId)
                && NpcRescueScanner.FindExactObject(sourceId, null, out duplicateSource) != null)
            {
                return NpcRescueOperationResult.Failed(
                    "The exact SourceID already exists in " + duplicateSource
                    + ". Use the preserved/living/graveyard path instead; no duplicate was created.");
            }

            GameObjectBlueprint blueprint = NpcRescueEligibility.GetBlueprint(sourceBlueprint);
            if (blueprint == null || !blueprint.HasPart("Brain"))
            {
                return NpcRescueOperationResult.Failed(
                    "SourceBlueprint '" + sourceBlueprint
                    + "' is missing or is not an NPC blueprint in this game build.");
            }

            if (NpcRescueEligibility.IsFixedNpcBlueprint(blueprint)
                && NpcRescueScanner.FindBlueprintObject(
                    sourceBlueprint,
                    null,
                    out duplicateSource) != null)
            {
                return NpcRescueOperationResult.Failed(
                    "A loaded/Vault/graveyard object with fixed blueprint '"
                    + sourceBlueprint + "' already exists in " + duplicateSource
                    + ". No duplicate was created.");
            }

            Cell destination;
            string error;
            if (!TryGetDestination(out destination, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            NpcRescueUniqueStateSnapshot unique;
            if (!NpcRescueUniqueStateSnapshot.TryForBlueprintCreation(
                blueprint,
                sourceId,
                out unique,
                out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            GameObject created = null;
            bool fixedBlueprint = NpcRescueEligibility.IsFixedNpcBlueprint(blueprint);
            Action<GameObject> initializeIdentity = delegate(GameObject pending)
            {
                if (pending == null)
                {
                    return;
                }
                if (!string.IsNullOrEmpty(sourceId))
                {
                    pending.ID = sourceId;
                }
                if (!fixedBlueprint && !string.IsNullOrEmpty(creatureName))
                {
                    pending.DisplayName = creatureName;
                    pending.HasProperName = true;
                }
            };
            try
            {
                unique.NeutralizeForCreation();
                created = GameObjectFactory.Factory.CreateObject(
                    sourceBlueprint,
                    BonusModChance: 0,
                    SetModNumber: 0,
                    AutoMod: null,
                    BeforeObjectCreated: initializeIdentity,
                    AfterObjectCreated: null,
                    Context: "Wish",
                    ProvideInventory: null);
                if (created == null)
                {
                    throw new InvalidOperationException("The vanilla object factory returned no object.");
                }
                if (!string.Equals(created.Blueprint, sourceBlueprint, StringComparison.Ordinal)
                    || created.Brain == null)
                {
                    throw new InvalidOperationException(
                        "The vanilla object factory returned an invalid replacement instead of the requested NPC blueprint.");
                }
                // BeforeObjectCreated runs before native creation events. Repeat
                // after return in case a native event replaced the object reference.
                initializeIdentity(created);

                if (!unique.TryApplyAlive(created, out error))
                {
                    throw new InvalidOperationException(error);
                }
                PrepareCreatedObject(created);
                Place(created, destination);
                TryMakeActive(created);

                QudTweakerLog.Info(
                    "NPC Rescue rebuilt corpse evidence as " + NpcRescueRuntime.ObjectId(created)
                    + " [" + created.Blueprint + "] without consuming the corpse.");
                return NpcRescueOperationResult.Succeeded(
                    "Rebuilt " + NpcRescueRuntime.DisplayName(created)
                    + " from corpse evidence. This is a new object, not the original. "
                    + (string.IsNullOrEmpty(sourceId)
                        ? "No old object ID was available. "
                        : "The corpse SourceID was reused. ")
                    + "Random state, default equipment/inventory, and quest state may differ or duplicate; the corpse was not consumed.");
            }
            catch (Exception exception)
            {
                string cleanupWarning;
                if (!TryDisposeFailedCreation(created, out cleanupWarning))
                {
                    QudTweakerLog.Error(
                        "NPC Rescue corpse reconstruction failed and the new object could not be safely removed.",
                        exception);
                    return NpcRescueOperationResult.Failed(
                        "Reconstruction failed, and the new object may still exist at "
                        + NpcRescueRuntime.DescribeLocation(created)
                        + ". GameUnique state was left bound to that object rather than rolled back. "
                        + "Do not retry or save until you inspect it. Error: " + exception.Message
                        + (string.IsNullOrEmpty(cleanupWarning) ? string.Empty : " / cleanup: " + cleanupWarning));
                }
                try
                {
                    unique.Rollback();
                }
                catch (Exception rollbackException)
                {
                    QudTweakerLog.Error(
                        "NPC Rescue corpse reconstruction failed, and GameUnique rollback also failed.",
                        new AggregateException(exception, rollbackException));
                    return NpcRescueOperationResult.Failed(
                        "Reconstruction failed and GameUnique rollback also failed. Inspect the save before continuing: "
                        + exception.Message + " / " + rollbackException.Message);
                }

                QudTweakerLog.Warn(
                    "NPC Rescue corpse reconstruction rolled back after an error: " + exception
                    + (string.IsNullOrEmpty(cleanupWarning) ? string.Empty : " Cleanup warning: " + cleanupWarning));
                return NpcRescueOperationResult.Failed(
                    "No reconstructed NPC was kept. The operation rolled back after: " + exception.Message
                    + (string.IsNullOrEmpty(cleanupWarning) ? string.Empty : " Cleanup warning: " + cleanupWarning));
            }
        }

        public static NpcRescueOperationResult RecreateFixedBlueprint(
            GameObjectBlueprint blueprint)
        {
            if (!NpcRescueEligibility.IsFixedNpcBlueprint(blueprint))
            {
                return NpcRescueOperationResult.Failed(
                    "That blueprint is no longer an eligible fixed named NPC blueprint.");
            }

            string duplicateSource;
            if (NpcRescueScanner.FindBlueprintObject(
                blueprint.Name,
                null,
                out duplicateSource) != null)
            {
                return NpcRescueOperationResult.Failed(
                    "An object with blueprint '" + blueprint.Name + "' already exists in "
                    + duplicateSource + ". No duplicate was created.");
            }

            Cell destination;
            string error;
            if (!TryGetDestination(out destination, out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            NpcRescueUniqueStateSnapshot unique;
            if (!NpcRescueUniqueStateSnapshot.TryForBlueprintCreation(
                blueprint,
                null,
                out unique,
                out error))
            {
                return NpcRescueOperationResult.Failed(error);
            }

            GameObject created = null;
            try
            {
                unique.NeutralizeForCreation();
                created = GameObjectFactory.Factory.CreateObject(
                    blueprint.Name,
                    BonusModChance: 0,
                    SetModNumber: 0,
                    AutoMod: null,
                    BeforeObjectCreated: null,
                    AfterObjectCreated: null,
                    Context: "Wish",
                    ProvideInventory: null);
                if (created == null)
                {
                    throw new InvalidOperationException("The vanilla object factory returned no object.");
                }
                if (!string.Equals(created.Blueprint, blueprint.Name, StringComparison.Ordinal)
                    || created.Brain == null)
                {
                    throw new InvalidOperationException(
                        "The vanilla object factory returned an invalid replacement instead of the requested NPC blueprint.");
                }
                if (!unique.TryApplyAlive(created, out error))
                {
                    throw new InvalidOperationException(error);
                }

                PrepareCreatedObject(created);
                Place(created, destination);
                TryMakeActive(created);
                QudTweakerLog.Info(
                    "NPC Rescue recreated fixed blueprint " + blueprint.Name
                    + " as object " + NpcRescueRuntime.ObjectId(created) + ".");
                return NpcRescueOperationResult.Succeeded(
                    "Created a new " + NpcRescueRuntime.DisplayName(created)
                    + " beside you from fixed blueprint '" + blueprint.Name + "'. "
                    + "This may still duplicate an original in an unloaded zone. Default inventory may duplicate, "
                    + "and quest state was not changed.");
            }
            catch (Exception exception)
            {
                string cleanupWarning;
                if (!TryDisposeFailedCreation(created, out cleanupWarning))
                {
                    QudTweakerLog.Error(
                        "NPC Rescue blueprint recreation failed and the new object could not be safely removed.",
                        exception);
                    return NpcRescueOperationResult.Failed(
                        "Blueprint recreation failed, and the new object may still exist at "
                        + NpcRescueRuntime.DescribeLocation(created)
                        + ". GameUnique state was left bound to that object rather than rolled back. "
                        + "Do not retry or save until you inspect it. Error: " + exception.Message
                        + (string.IsNullOrEmpty(cleanupWarning) ? string.Empty : " / cleanup: " + cleanupWarning));
                }
                try
                {
                    unique.Rollback();
                }
                catch (Exception rollbackException)
                {
                    QudTweakerLog.Error(
                        "NPC Rescue blueprint recreation failed, and GameUnique rollback also failed.",
                        new AggregateException(exception, rollbackException));
                    return NpcRescueOperationResult.Failed(
                        "Blueprint recreation failed and GameUnique rollback also failed. Inspect the save: "
                        + exception.Message + " / " + rollbackException.Message);
                }
                return NpcRescueOperationResult.Failed(
                    "No recreated NPC was kept. The operation rolled back after: " + exception.Message
                    + (string.IsNullOrEmpty(cleanupWarning) ? string.Empty : " Cleanup warning: " + cleanupWarning));
            }
        }

        private static bool TryRejectDuplicate(GameObject obj, out string error)
        {
            error = null;
            string id = NpcRescueRuntime.ObjectId(obj);
            string source;
            if (NpcRescueScanner.FindExactObject(id, obj, out source) != null)
            {
                error = "Another object with the same ID already exists in " + source
                    + ". The selected original was not restored.";
                return false;
            }

            GameObjectBlueprint blueprint = NpcRescueEligibility.GetBlueprint(obj.Blueprint);
            if (NpcRescueEligibility.IsFixedNpcBlueprint(blueprint)
                && NpcRescueScanner.FindBlueprintObject(obj.Blueprint, obj, out source) != null)
            {
                error = "Another loaded/Vault/graveyard object with fixed blueprint '"
                    + obj.Blueprint + "' already exists in " + source
                    + ". The selected original was not restored.";
                return false;
            }
            return true;
        }

        private static void PrepareExactObject(GameObject obj)
        {
            NpcRescueRuntime.ClearDying(obj);
            obj.Flags &= ~GameObject.FLAG_GRAVEYARD;
            obj.RestorePristineHealth(UseHeal: false, SkipEffects: false);
            obj.StopFighting(Involuntary: false);
        }

        private static void PrepareCreatedObject(GameObject obj)
        {
            NpcRescueRuntime.ClearDying(obj);
            obj.Flags &= ~GameObject.FLAG_GRAVEYARD;
            obj.StopFighting(Involuntary: false);
        }

        private static bool TryGetDestination(out Cell destination, out string error)
        {
            destination = null;
            error = null;
            GameObject player = The.Player;
            Cell origin = player?.CurrentCell;
            if (origin == null)
            {
                error = "The player is not in a stable map cell.";
                return false;
            }

            destination = origin.GetFirstEmptyAdjacentCell();
            if (destination == null)
            {
                error = "There is no empty adjacent cell. Move to an open area and try again; no object was changed.";
                return false;
            }
            return true;
        }

        private static void Place(GameObject obj, Cell destination)
        {
            // Match vanilla Reconstitution's normal Cell.AddObject path so every
            // ordinary enter-cell, gravity, Brain activation, and stacking rule
            // gets its standard chance to run. A refusal is detected below and
            // rolled back by the caller.
            destination.AddObject(obj);
            if (!ReferenceEquals(obj.CurrentCell, destination))
            {
                throw new InvalidOperationException(
                    "The game did not retain the NPC in the selected adjacent cell.");
            }
        }

        private static void TryMakeActive(GameObject obj)
        {
            try
            {
                obj.MakeActive(false);
            }
            catch (Exception exception)
            {
                QudTweakerLog.Warn(
                    "NPC Rescue placed " + NpcRescueRuntime.ObjectId(obj)
                    + " but the explicit MakeActive fallback failed: " + exception);
            }
        }

        private static NpcRescueOperationResult RollBackToVault(
            string key,
            GameObject obj,
            NpcRescueUniqueStateSnapshot unique,
            Exception cause)
        {
            Exception detachError = null;
            try
            {
                DetachFromMap(obj);
            }
            catch (Exception exception)
            {
                detachError = exception;
            }

            if (obj?.CurrentCell != null)
            {
                QudTweakerLog.Error(
                    "NPC Rescue restoration failed, but the original object could not be detached for Vault rollback.",
                    detachError == null ? cause : new AggregateException(cause, detachError));
                return NpcRescueOperationResult.Failed(
                    "Restoration reported an error, but the original NPC remains on the map at "
                    + NpcRescueRuntime.DescribeLocation(obj)
                    + ". It was not also returned to the Vault, and its alive GameUnique state was retained. "
                    + "Do not retry until you inspect it. Error: " + cause.Message);
            }

            Exception uniqueError = null;
            try
            {
                unique.Rollback();
            }
            catch (Exception exception)
            {
                uniqueError = exception;
            }

            string returnError;
            bool returned = false;
            try
            {
                returned = NpcRescueVault.TryReturn(key, obj, out returnError);
            }
            catch (Exception exception)
            {
                returnError = exception.Message;
            }

            if (!returned)
            {
                Exception rollbackError = new InvalidOperationException(returnError ?? "unknown Vault return error");
                QudTweakerLog.Error(
                    "NPC Rescue restoration failed, and returning the detached original object to the Vault also failed.",
                    uniqueError == null
                        ? new AggregateException(cause, rollbackError)
                        : new AggregateException(cause, uniqueError, rollbackError));
                return NpcRescueOperationResult.Failed(
                    "Restoration failed and the detached original could not be confirmed back in the Vault. "
                    + "Do not save until you inspect the log. Error: " + cause.Message
                    + " / Vault rollback: " + returnError);
            }

            if (uniqueError != null)
            {
                QudTweakerLog.Error(
                    "NPC Rescue returned the original to the Vault, but GameUnique rollback failed.",
                    new AggregateException(cause, uniqueError));
                return NpcRescueOperationResult.Failed(
                    "Restoration failed and the original returned to the Vault, but its GameUnique state "
                    + "could not be rolled back. Inspect the log before retrying: " + uniqueError.Message);
            }

            QudTweakerLog.Warn(
                "NPC Rescue restoration rolled the original object back into the Vault after: " + cause);
            return NpcRescueOperationResult.Failed(
                "Restoration failed, but the original object was returned to the Rescue Vault. "
                + "It may already have had health/death effects normalized. Error: " + cause.Message);
        }

        private static NpcRescueOperationResult RollBackToGraveyard(
            Graveyard graveyard,
            GameObject obj,
            NpcRescueUniqueStateSnapshot unique,
            Exception cause)
        {
            Exception detachError = null;
            try
            {
                DetachFromMap(obj);
            }
            catch (Exception exception)
            {
                detachError = exception;
            }

            if (obj?.CurrentCell != null)
            {
                QudTweakerLog.Error(
                    "NPC Rescue graveyard recovery failed, but the original object could not be detached for rollback.",
                    detachError == null ? cause : new AggregateException(cause, detachError));
                return NpcRescueOperationResult.Failed(
                    "Recovery reported an error, but the original NPC remains on the map at "
                    + NpcRescueRuntime.DescribeLocation(obj)
                    + ". It was not also returned to the graveyard, and its alive GameUnique state was retained. "
                    + "Do not retry until you inspect it. Error: " + cause.Message);
            }

            Exception uniqueError = null;
            try
            {
                unique.Rollback();
            }
            catch (Exception exception)
            {
                uniqueError = exception;
            }

            Exception storageError = null;
            bool returnedToGraveyard = false;
            try
            {
                graveyard.Add(obj);
                returnedToGraveyard = true;
            }
            catch (Exception exception)
            {
                storageError = exception;
            }

            if (!returnedToGraveyard)
            {
                string fallbackError;
                string fallbackKey = NpcRescueVault.KeyPrefix
                    + NpcRescueRuntime.ObjectId(obj) + ".graveyard-rollback";
                try
                {
                    if (NpcRescueVault.TryReturn(fallbackKey, obj, out fallbackError))
                    {
                        QudTweakerLog.Error(
                            "NPC Rescue could not return an object to its graveyard; it was preserved in the Rescue Vault fallback instead.",
                            storageError);
                        return NpcRescueOperationResult.Failed(
                            "Recovery failed and graveyard rollback failed, but the original object was preserved "
                            + "as a Rescue Vault fallback. Its health/death effects may already be normalized."
                            + (uniqueError == null ? string.Empty : " GameUnique rollback also failed: " + uniqueError.Message));
                    }
                }
                catch (Exception exception)
                {
                    fallbackError = exception.Message;
                }

                QudTweakerLog.Error(
                    "NPC Rescue graveyard recovery, graveyard rollback, and Vault fallback all failed.",
                    uniqueError == null
                        ? new AggregateException(cause, storageError ?? new Exception("graveyard storage failed"))
                        : new AggregateException(cause, uniqueError, storageError ?? new Exception("graveyard storage failed")));
                return NpcRescueOperationResult.Failed(
                    "Recovery and both storage rollback paths failed. Do not save until you inspect the log: "
                    + cause.Message + " / " + (fallbackError ?? "unknown Vault fallback error"));
            }

            if (uniqueError != null)
            {
                QudTweakerLog.Error(
                    "NPC Rescue returned the original to its graveyard, but GameUnique rollback failed.",
                    new AggregateException(cause, uniqueError));
                return NpcRescueOperationResult.Failed(
                    "Recovery failed and the original returned to its graveyard, but GameUnique rollback failed: "
                    + uniqueError.Message);
            }

            QudTweakerLog.Warn(
                "NPC Rescue returned an object to its graveyard after restoration failed: " + cause);
            return NpcRescueOperationResult.Failed(
                "Restoration failed, but the original object was returned to its graveyard. "
                + "It may already have had health/death effects normalized. Error: " + cause.Message);
        }

        private static void DetachFromMap(GameObject obj)
        {
            if (obj?.Physics != null && obj.CurrentCell != null)
            {
                obj.Physics.TeardownForDestroy(MoveToGraveyard: false, Silent: true);
            }
        }

        private static bool TryDisposeFailedCreation(GameObject obj, out string warning)
        {
            warning = null;
            if (obj == null)
            {
                return true;
            }

            try
            {
                DetachFromMap(obj);
            }
            catch (Exception exception)
            {
                warning = "detach failed: " + exception.Message;
            }

            if (obj.CurrentCell != null)
            {
                return false;
            }

            try
            {
                GameUnique unique = obj.GetPart<GameUnique>();
                if (unique != null)
                {
                    // GameUnique queues a post-creation CheckState. Blank its keys so a
                    // failed, pooled object cannot rewrite the restored global snapshot.
                    unique.State = null;
                    unique.DeathState = null;
                }
            }
            catch (Exception exception)
            {
                warning = AppendWarning(warning, "could not suppress queued GameUnique state: " + exception.Message);
                return false;
            }

            try
            {
                obj.Pool();
            }
            catch (Exception exception)
            {
                warning = AppendWarning(warning, "pooling failed after safe detach: " + exception.Message);
                QudTweakerLog.Warn(
                    "NPC Rescue could not fully pool a failed newly-created object: " + exception);
            }
            return true;
        }

        private static string AppendWarning(string existing, string addition)
        {
            return string.IsNullOrEmpty(existing)
                ? addition
                : existing + "; " + addition;
        }
    }
}
