using System;
using System.Collections.Generic;
using System.Text;
using XRL;
using XRL.UI;
using XRL.Wish;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Effects;
using XRL.World.Parts;

namespace QudTweaker
{
    [HasWishCommand]
    internal static class QudTweakerDiagnostics
    {
        [WishCommand("qudtweaker:reload", null)]
        public static bool ReloadConfig()
        {
            string message;
            QudTweakerConfig.Reload(out message);
            Popup.Show(message);
            return true;
        }

        [WishCommand("qudtweaker:audit", null)]
        public static bool Audit()
        {
            string report = BuildFootprintReport(The.Player);
            QudTweakerLog.Info(report);
            Popup.Show(report);
            return true;
        }

        [WishCommand("qudtweaker:uninstall", null)]
        public static bool PrepareUninstall()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("QudTweaker uninstall report");
            text.AppendLine();
            text.AppendLine(BuildFootprintReport(The.Player));
            text.AppendLine();
            text.AppendLine("If you want managed body slots removed, keep QudTweaker and the body feature enabled, set every extra count to 0, return to play, and verify that equipment and cybernetics reached inventory first.");
            text.AppendLine("Then disable the mod, save from a stable state, quit to desktop, remove the folder, and load and save once without it.");
            text.AppendLine("Any managed body slots not reduced to 0, plus other acquired vanilla mods, mutations, and results, remain persistent.");
            text.AppendLine("To restore the first recorded appearance, use qudtweaker:appearance before removal; otherwise the selected base-game Render remains safely persistent.");
            text.AppendLine("Before removal, use qudtweaker:npc-rescue to restore every Rescue Vault NPC you want to keep. Unrestored prefixed CachedObjects remain invisible without this menu.");
            string report = text.ToString();
            QudTweakerLog.Info(report);
            Popup.Show(report);
            return true;
        }

        internal static string BuildFootprintReport(GameObject player)
        {
            int objects = 0;
            int customParts = 0;
            int customEffects = 0;
            int customProperties = 0;
            int managedSlots = 0;
            HashSet<GameObject> seen = new HashSet<GameObject>();
            Queue<GameObject> queue = new Queue<GameObject>();
            if (player != null)
            {
                queue.Enqueue(player);
                List<GameObject> carried = player.GetInventoryDirectAndEquipment();
                if (carried != null)
                {
                    for (int i = 0; i < carried.Count; i++)
                    {
                        queue.Enqueue(carried[i]);
                    }
                }
                Body playerBody = player.Body;
                if (playerBody != null)
                {
                    List<GameObject> implants = playerBody.GetInstalledCybernetics();
                    for (int i = 0; i < implants.Count; i++)
                    {
                        queue.Enqueue(implants[i]);
                    }
                }
                Cell cell = player.CurrentCell;
                if (cell?.ParentZone != null)
                {
                    List<GameObject> zoneObjects = cell.ParentZone.GetObjects();
                    for (int i = 0; i < zoneObjects.Count; i++)
                    {
                        queue.Enqueue(zoneObjects[i]);
                    }
                }
            }

            while (queue.Count > 0)
            {
                GameObject current = queue.Dequeue();
                if (current == null || !seen.Add(current))
                {
                    continue;
                }
                objects++;

                if (current.PartsList != null)
                {
                    for (int i = 0; i < current.PartsList.Count; i++)
                    {
                        IPart part = current.PartsList[i];
                        if (part != null && IsQudTweakerType(part.GetType()))
                        {
                            customParts++;
                        }
                    }
                }
                if (current._Effects != null)
                {
                    for (int i = 0; i < current._Effects.Count; i++)
                    {
                        Effect effect = current._Effects[i];
                        if (effect != null && IsQudTweakerType(effect.GetType()))
                        {
                            customEffects++;
                        }
                    }
                }
                if (current.IntProperty != null)
                {
                    foreach (string key in current.IntProperty.Keys)
                    {
                        if (key.IndexOf("QudTweaker", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            customProperties++;
                        }
                    }
                }
                if (current.Property != null)
                {
                    foreach (string key in current.Property.Keys)
                    {
                        if (key.IndexOf("QudTweaker", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            customProperties++;
                        }
                    }
                }

                Inventory inventory = current.GetPart<Inventory>();
                if (inventory != null)
                {
                    List<GameObject> contents = inventory.GetObjectsDirect();
                    for (int i = 0; i < contents.Count; i++)
                    {
                        queue.Enqueue(contents[i]);
                    }
                }
            }

            try
            {
                if (player != null && player.Body != null)
                {
                    List<BodyPart> parts = player.Body.GetParts(EvenIfDismembered: true);
                    for (int i = 0; i < parts.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(parts[i].Manager)
                            && (parts[i].Manager.StartsWith(ExtraEquipmentSlotManager.ManagerPrefix, StringComparison.Ordinal)
                                || parts[i].Manager.StartsWith(PersistentBodyExpansion.ManagerPrefix, StringComparison.Ordinal)))
                        {
                            managedSlots++;
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce("audit-body", "Could not inspect player body slots during the footprint audit.", exception);
            }

            return "Scanned objects: " + objects
                + Environment.NewLine + "Serialized QudTweaker parts: " + customParts
                + Environment.NewLine + "Serialized QudTweaker effects: " + customEffects
                + Environment.NewLine + "Serialized QudTweaker object properties: " + customProperties
                + Environment.NewLine + "Currently present vanilla managed body slots: " + managedSlots
                + Environment.NewLine + "NPC Rescue Vault original objects: " + NpcRescueVault.Count
                + Environment.NewLine + "Audit scope: player, current zone, and inspected nested inventories; not the whole world save"
                + Environment.NewLine + "Runtime config: " + QudTweakerConfig.FilePath
                + Environment.NewLine + "Appearance baseline state: " + QudTweakerPaths.AppearanceBaselineStateFile;
        }

        private static bool IsQudTweakerType(Type type)
        {
            return type != null
                && !string.IsNullOrEmpty(type.FullName)
                && type.FullName.StartsWith("QudTweaker.", StringComparison.Ordinal);
        }
    }
}
