using System;
using System.Collections.Generic;
using XRL;
using XRL.World;

namespace QudTweaker
{
    internal static class NpcRescueScanner
    {
        public static List<NpcRescueVaultEntry> ScanVault(string query = null)
        {
            List<NpcRescueVaultEntry> entries = NpcRescueVault.Snapshot();
            entries.RemoveAll(delegate(NpcRescueVaultEntry entry)
            {
                return !Matches(entry.Object, query)
                    && !NpcRescueRuntime.ContainsIgnoreCase(entry.Key, query);
            });
            entries.Sort(delegate(NpcRescueVaultEntry left, NpcRescueVaultEntry right)
            {
                return CompareObjects(left.Object, right.Object);
            });
            return entries;
        }

        public static List<NpcRescueLivingEntry> ScanLiving(string query)
        {
            List<NpcRescueLivingEntry> result = new List<NpcRescueLivingEntry>();
            ZoneManager manager = The.ZoneManager;
            if (manager == null)
            {
                return result;
            }

            List<GameObject> objects;
            try
            {
                objects = manager.FindObjects(delegate(GameObject obj)
                {
                    return NpcRescueEligibility.IsBrowsableLivingNpc(obj)
                        && Matches(obj, query);
                });
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "npc-rescue-scan-living",
                    "NPC Rescue could not finish the living-NPC scan.",
                    exception);
                return result;
            }

            HashSet<GameObject> seen = new HashSet<GameObject>();
            for (int index = 0; index < objects.Count; index++)
            {
                GameObject obj = objects[index];
                if (obj != null && seen.Add(obj) && obj.CurrentCell != null)
                {
                    result.Add(new NpcRescueLivingEntry(
                        obj,
                        NpcRescueRuntime.DescribeLocation(obj)));
                }
            }
            result.Sort(delegate(NpcRescueLivingEntry left, NpcRescueLivingEntry right)
            {
                return CompareObjects(left.Object, right.Object);
            });
            return result;
        }

        public static List<NpcRescueGraveyardEntry> ScanGraveyards(string query = null)
        {
            List<NpcRescueGraveyardEntry> result = new List<NpcRescueGraveyardEntry>();
            HashSet<Graveyard> seenGraveyards = new HashSet<Graveyard>();
            AddGraveyard(
                result,
                seenGraveyards,
                The.Graveyard,
                "global/transition graveyard",
                query);

            ZoneManager manager = The.ZoneManager;
            if (manager != null)
            {
                AddZoneGraveyard(result, seenGraveyards, manager.ActiveZone, query);
                if (manager.CachedZones != null)
                {
                    List<Zone> zones = new List<Zone>(manager.CachedZones.Values);
                    for (int index = 0; index < zones.Count; index++)
                    {
                        AddZoneGraveyard(result, seenGraveyards, zones[index], query);
                    }
                }
            }

            result.Sort(delegate(NpcRescueGraveyardEntry left, NpcRescueGraveyardEntry right)
            {
                return CompareObjects(left.Object, right.Object);
            });
            return result;
        }

        public static List<NpcRescueCorpseEntry> ScanCorpses(string query = null)
        {
            List<NpcRescueCorpseEntry> result = new List<NpcRescueCorpseEntry>();
            HashSet<GameObject> seen = new HashSet<GameObject>();

            try
            {
                List<GameObject> zoneObjects = The.ActiveZone?.GetObjects();
                AddCorpses(result, seen, zoneObjects, false, query);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "npc-rescue-scan-corpses-zone",
                    "NPC Rescue could not inspect every object in the active zone for corpse evidence.",
                    exception);
            }

            try
            {
                List<GameObject> inventory = The.Player?.GetWholeInventory();
                AddCorpses(result, seen, inventory, true, query);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "npc-rescue-scan-corpses-inventory",
                    "NPC Rescue could not inspect the whole player inventory for corpse evidence.",
                    exception);
            }

            result.Sort(delegate(NpcRescueCorpseEntry left, NpcRescueCorpseEntry right)
            {
                return string.Compare(
                    left.CreatureName ?? left.SourceBlueprint,
                    right.CreatureName ?? right.SourceBlueprint,
                    StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        public static List<GameObjectBlueprint> ScanFixedBlueprints(string query)
        {
            List<GameObjectBlueprint> result = new List<GameObjectBlueprint>();
            List<GameObjectBlueprint> blueprints = GameObjectFactory.Factory?.BlueprintList;
            if (blueprints == null)
            {
                return result;
            }

            for (int index = 0; index < blueprints.Count; index++)
            {
                GameObjectBlueprint blueprint = blueprints[index];
                if (!NpcRescueEligibility.IsFixedNpcBlueprint(blueprint))
                {
                    continue;
                }

                string displayName = null;
                try
                {
                    displayName = blueprint.DisplayName();
                }
                catch
                {
                }
                if (NpcRescueRuntime.ContainsIgnoreCase(blueprint.Name, query)
                    || NpcRescueRuntime.ContainsIgnoreCase(displayName, query))
                {
                    result.Add(blueprint);
                }
            }

            result.Sort(delegate(GameObjectBlueprint left, GameObjectBlueprint right)
            {
                return string.Compare(
                    SafeBlueprintDisplayName(left),
                    SafeBlueprintDisplayName(right),
                    StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        public static GameObject FindExactObject(
            string id,
            GameObject ignore,
            out string source)
        {
            source = null;
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            GameObject player = The.Player;
            if (!ReferenceEquals(player, ignore)
                && string.Equals(NpcRescueRuntime.ObjectId(player), id, StringComparison.Ordinal))
            {
                source = "the current player object";
                return player;
            }

            try
            {
                GameObject living = The.ZoneManager?.FindObjectByID(id);
                if (living != null && !ReferenceEquals(living, ignore))
                {
                    source = "a living/loaded object at " + NpcRescueRuntime.DescribeLocation(living);
                    return living;
                }
            }
            catch
            {
            }

            List<NpcRescueVaultEntry> vault = NpcRescueVault.Snapshot();
            for (int index = 0; index < vault.Count; index++)
            {
                GameObject candidate = vault[index].Object;
                if (!ReferenceEquals(candidate, ignore)
                    && string.Equals(NpcRescueRuntime.ObjectId(candidate), id, StringComparison.Ordinal))
                {
                    source = "another Rescue Vault entry";
                    return candidate;
                }
            }

            List<NpcRescueGraveyardEntry> graveyards = ScanGraveyards();
            for (int index = 0; index < graveyards.Count; index++)
            {
                GameObject candidate = graveyards[index].Object;
                if (!ReferenceEquals(candidate, ignore)
                    && string.Equals(NpcRescueRuntime.ObjectId(candidate), id, StringComparison.Ordinal))
                {
                    source = "the " + graveyards[index].Location;
                    return candidate;
                }
            }
            return null;
        }

        public static GameObject FindBlueprintObject(
            string blueprint,
            GameObject ignore,
            out string source)
        {
            source = null;
            if (string.IsNullOrEmpty(blueprint))
            {
                return null;
            }

            try
            {
                List<GameObject> living = The.ZoneManager?.FindObjects(delegate(GameObject obj)
                {
                    return obj != null
                        && !ReferenceEquals(obj, ignore)
                        && string.Equals(obj.Blueprint, blueprint, StringComparison.Ordinal);
                });
                if (living != null && living.Count > 0)
                {
                    source = "a living/loaded object at " + NpcRescueRuntime.DescribeLocation(living[0]);
                    return living[0];
                }
            }
            catch
            {
            }

            List<NpcRescueVaultEntry> vault = NpcRescueVault.Snapshot();
            for (int index = 0; index < vault.Count; index++)
            {
                GameObject candidate = vault[index].Object;
                if (!ReferenceEquals(candidate, ignore)
                    && string.Equals(candidate.Blueprint, blueprint, StringComparison.Ordinal))
                {
                    source = "a Rescue Vault entry";
                    return candidate;
                }
            }

            List<NpcRescueGraveyardEntry> graveyards = ScanGraveyards();
            for (int index = 0; index < graveyards.Count; index++)
            {
                GameObject candidate = graveyards[index].Object;
                if (!ReferenceEquals(candidate, ignore)
                    && string.Equals(candidate.Blueprint, blueprint, StringComparison.Ordinal))
                {
                    source = "the " + graveyards[index].Location;
                    return candidate;
                }
            }
            return null;
        }

        public static string SafeBlueprintDisplayName(GameObjectBlueprint blueprint)
        {
            if (blueprint == null)
            {
                return "<missing blueprint>";
            }
            try
            {
                string display = blueprint.DisplayName();
                return string.IsNullOrEmpty(display) ? blueprint.Name : display;
            }
            catch
            {
                return blueprint.Name ?? "<unreadable blueprint>";
            }
        }

        private static void AddZoneGraveyard(
            List<NpcRescueGraveyardEntry> result,
            HashSet<Graveyard> seen,
            Zone zone,
            string query)
        {
            Graveyard graveyard = NpcRescueRuntime.GetExistingGraveyard(zone);
            AddGraveyard(
                result,
                seen,
                graveyard,
                NpcRescueRuntime.DescribeZone(zone) + " graveyard",
                query);
        }

        private static void AddGraveyard(
            List<NpcRescueGraveyardEntry> result,
            HashSet<Graveyard> seen,
            Graveyard graveyard,
            string location,
            string query)
        {
            ICollection<GameObject> graveyardObjects = NpcRescueGraveyardAccess.Objects(graveyard);
            if (graveyard == null || !seen.Add(graveyard) || graveyardObjects == null)
            {
                return;
            }

            GameObject[] objects;
            try
            {
                objects = new GameObject[graveyardObjects.Count];
                graveyardObjects.CopyTo(objects, 0);
            }
            catch
            {
                return;
            }

            for (int index = 0; index < objects.Length; index++)
            {
                GameObject obj = objects[index];
                if (NpcRescueEligibility.IsBrowsableGraveyardNpc(obj)
                    && Matches(obj, query))
                {
                    result.Add(new NpcRescueGraveyardEntry(graveyard, obj, location));
                }
            }
        }

        private static void AddCorpses(
            List<NpcRescueCorpseEntry> result,
            HashSet<GameObject> seen,
            IList<GameObject> objects,
            bool playerInventory,
            string query)
        {
            if (objects == null)
            {
                return;
            }

            for (int index = 0; index < objects.Count; index++)
            {
                GameObject obj = objects[index];
                if (obj == null || !seen.Add(obj))
                {
                    continue;
                }

                string sourceBlueprint = obj.GetStringProperty("SourceBlueprint", null);
                string sourceId = obj.GetStringProperty("SourceID", null);
                if (string.IsNullOrEmpty(sourceBlueprint) && string.IsNullOrEmpty(sourceId))
                {
                    continue;
                }

                string creatureName = obj.GetStringProperty("CreatureName", null);
                if (!NpcRescueRuntime.ContainsIgnoreCase(creatureName, query)
                    && !NpcRescueRuntime.ContainsIgnoreCase(sourceBlueprint, query)
                    && !NpcRescueRuntime.ContainsIgnoreCase(sourceId, query))
                {
                    continue;
                }

                GameObjectBlueprint blueprint = NpcRescueEligibility.GetBlueprint(sourceBlueprint);
                result.Add(new NpcRescueCorpseEntry(
                    obj,
                    sourceId,
                    sourceBlueprint,
                    creatureName,
                    obj.GetStringProperty("DeathReason", null),
                    playerInventory ? "player inventory" : NpcRescueRuntime.DescribeLocation(obj),
                    NpcRescueEligibility.IsFixedNpcBlueprint(blueprint)));
            }
        }

        private static bool Matches(GameObject obj, string query)
        {
            return string.IsNullOrEmpty(query)
                || NpcRescueRuntime.ContainsIgnoreCase(NpcRescueRuntime.DisplayName(obj), query)
                || NpcRescueRuntime.ContainsIgnoreCase(NpcRescueRuntime.Blueprint(obj), query)
                || NpcRescueRuntime.ContainsIgnoreCase(NpcRescueRuntime.ObjectId(obj), query);
        }

        private static int CompareObjects(GameObject left, GameObject right)
        {
            int byName = string.Compare(
                NpcRescueRuntime.DisplayName(left),
                NpcRescueRuntime.DisplayName(right),
                StringComparison.OrdinalIgnoreCase);
            if (byName != 0)
            {
                return byName;
            }
            return string.Compare(
                NpcRescueRuntime.ObjectId(left),
                NpcRescueRuntime.ObjectId(right),
                StringComparison.Ordinal);
        }
    }
}
