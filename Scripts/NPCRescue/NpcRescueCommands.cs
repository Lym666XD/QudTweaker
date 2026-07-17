using System;
using System.Collections.Generic;
using System.Text;
using XRL;
using XRL.UI;
using XRL.Wish;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudTweaker
{
    [HasWishCommand]
    internal static class NpcRescueCommands
    {
        private const int MenuResultLimit = 200;

        [WishCommand(Command = "qudtweaker:npc-rescue")]
        public static bool OpenNpcRescue()
        {
            try
            {
                QudTweakerBootstrap.EnsureInitialized("NPC Rescue wish");
                if (The.Player?.CurrentCell == null || The.ZoneManager == null)
                {
                    Popup.ShowFail(
                        "NPC Rescue requires a loaded player in a stable map cell.");
                    return true;
                }
                ShowMainMenu();
            }
            catch (Exception exception)
            {
                QudTweakerLog.Error("NPC Rescue stopped after an unexpected menu error.", exception);
                Popup.ShowFail(
                    "NPC Rescue stopped after an unexpected error. No further action was taken; "
                    + "inspect the current map and QudTweaker.log before saving: " + exception.Message);
            }
            return true;
        }

        private static void ShowMainMenu()
        {
            while (true)
            {
                int vaultCount = NpcRescueVault.Count;
                string safetyStatus;
                if (QudTweakerFeatureGate.CanRun(QudTweakerOptions.NPCRescueEnabled))
                {
                    safetyStatus = "{{G|ACTIVE}}";
                }
                else if (!QudTweakerOptions.NPCRescueEnabled)
                {
                    safetyStatus = "{{y|disabled in Options}}";
                }
                else
                {
                    safetyStatus = "{{R|inactive: gameplay master/options not ready}}";
                }

                int choice = Popup.PickOption(
                    Title: "QudTweaker: NPC Rescue / Recovery",
                    Intro: "Future-death safety net: " + safetyStatus
                        + "\nRescue Vault: " + vaultCount + " preserved original object(s)"
                        + "\n\nPrefer green exact originals. Search covers loaded and in-memory cached zones only; "
                        + "not found does not mean dead. NPC recovery does not roll back quest steps.",
                    Options: new string[]
                    {
                        "{{G|Recover preserved original NPC}} (" + vaultCount + ")",
                        "{{C|Locate / recall a living NPC}}",
                        "{{Y|Recover a recent graveyard NPC}}",
                        "{{Y|Rebuild from corpse evidence}}",
                        "{{R|[UNSAFE] Recreate a fixed NPC blueprint}}",
                        "Open vanilla questdebug",
                        "Help, scope, and uninstall warning",
                        "Close"
                    },
                    MaxWidth: 78,
                    AllowEscape: true);

                if (choice < 0 || choice == 7)
                {
                    return;
                }

                switch (choice)
                {
                    case 0:
                        RecoverVault();
                        break;
                    case 1:
                        LocateLiving();
                        break;
                    case 2:
                        RecoverGraveyard();
                        break;
                    case 3:
                        RebuildCorpse();
                        break;
                    case 4:
                        RecreateBlueprint();
                        break;
                    case 5:
                        Wishing.HandleWish(The.Player, "questdebug");
                        return;
                    case 6:
                        ShowHelp();
                        break;
                }
            }
        }

        private static void RecoverVault()
        {
            List<NpcRescueVaultEntry> entries = NpcRescueScanner.ScanVault();
            if (entries.Count == 0)
            {
                Popup.Show(
                    "The Rescue Vault is empty. Only future deaths that occur while both the gameplay master "
                    + "and NPC Rescue safety net are enabled can enter it.");
                return;
            }

            string[] options = new string[entries.Count];
            for (int index = 0; index < entries.Count; index++)
            {
                options[index] = "{{G|[exact]}} " + NpcRescueRuntime.DisplayName(entries[index].Object)
                    + ObjectSuffix(entries[index].Object);
            }

            int selected = Pick(
                "Preserved Original NPCs",
                "Green entries are exact original GameObjects stored in the vanilla serialized object cache. "
                    + "Escape leaves every Vault entry untouched.",
                options);
            if (selected < 0)
            {
                return;
            }

            NpcRescueVaultEntry entry = entries[selected];
            GameObject obj = entry.Object;
            string detail = ObjectDetail(obj, "Rescue Vault")
                + "\n\n{{G|Exact original object.}} Its ID and dynamic state are retained. "
                + "Death-time drops stay where they fell; quest state is not rolled back."
                + "\n\nRestore this NPC beside the player?";
            if (Popup.ShowYesNo(detail) != DialogResult.Yes)
            {
                return;
            }
            ShowResult(NpcRescueRestorer.RestoreVault(entry));
        }

        private static void LocateLiving()
        {
            string query = AskSearch(
                "Search proper-name, quest-giver, and player-led living NPCs by name, blueprint, or object ID. "
                + "Leave blank to show every match in loaded/in-memory cached zones.");
            if (query == null)
            {
                return;
            }

            List<NpcRescueLivingEntry> entries = NpcRescueScanner.ScanLiving(query);
            if (!CheckResults(entries.Count, "living NPC", query))
            {
                return;
            }

            string[] options = new string[entries.Count];
            for (int index = 0; index < entries.Count; index++)
            {
                options[index] = "{{C|[living]}} " + NpcRescueRuntime.DisplayName(entries[index].Object)
                    + ObjectSuffix(entries[index].Object)
                    + " {{y|— " + entries[index].Location + "}}";
            }

            int selected = Pick(
                "Living NPC Search",
                "These are existing original objects. Selecting one shows its current loaded location; "
                    + "recall is optional and does not calm hostility.",
                options);
            if (selected < 0)
            {
                return;
            }

            NpcRescueLivingEntry entry = entries[selected];
            bool hostile = IsHostileToPlayer(entry.Object);
            string detail = ObjectDetail(entry.Object, "Living at " + entry.Location)
                + (hostile
                    ? "\n\n{{R|Warning: this NPC currently feels hostile toward the player. Recall will not calm it.}}"
                    : string.Empty)
                + "\n\nRecall this existing object to an empty cell beside the player? "
                + "Choose No to leave it at the displayed location.";
            if (Popup.ShowYesNo(detail) != DialogResult.Yes)
            {
                return;
            }
            ShowResult(NpcRescueRestorer.RecallLiving(entry));
        }

        private static void RecoverGraveyard()
        {
            string query = AskSearch(
                "Search recent in-memory graveyards by NPC name, blueprint, or ID. "
                + "Leave blank to show every proper-name, quest-giver, or player-led candidate.");
            if (query == null)
            {
                return;
            }

            List<NpcRescueGraveyardEntry> entries = NpcRescueScanner.ScanGraveyards(query);
            if (!CheckResults(entries.Count, "recent graveyard NPC", query))
            {
                return;
            }

            string[] options = new string[entries.Count];
            for (int index = 0; index < entries.Count; index++)
            {
                options[index] = "{{Y|[graveyard]}} " + NpcRescueRuntime.DisplayName(entries[index].Object)
                    + ObjectSuffix(entries[index].Object)
                    + " {{y|— " + entries[index].Location + "}}";
            }

            int selected = Pick(
                "Recent Graveyard NPCs",
                "Yellow entries are original objects, but they already completed vanilla OnDestroy/teardown. "
                    + "Graveyards are not saved and may disappear after unloading or reload.",
                options);
            if (selected < 0)
            {
                return;
            }

            NpcRescueGraveyardEntry entry = entries[selected];
            string detail = ObjectDetail(entry.Object, entry.Location)
                + "\n\n{{Y|This original object already completed the destroy path.}} "
                + "Recovery removes it from the in-memory graveyard, restores health, and places it beside you. "
                + "Dropped gear and quest state stay unchanged. Inspect the NPC before saving."
                + "\n\nAttempt graveyard recovery?";
            if (Popup.ShowYesNo(detail) != DialogResult.Yes)
            {
                return;
            }
            ShowResult(NpcRescueRestorer.RestoreGraveyard(entry));
        }

        private static void RebuildCorpse()
        {
            string query = AskSearch(
                "Search corpse evidence in the active zone and player inventory by creature name, "
                + "SourceBlueprint, or SourceID. Leave blank to show every match.");
            if (query == null)
            {
                return;
            }

            List<NpcRescueCorpseEntry> entries = NpcRescueScanner.ScanCorpses(query);
            if (!CheckResults(entries.Count, "corpse evidence", query))
            {
                return;
            }

            string[] options = new string[entries.Count];
            for (int index = 0; index < entries.Count; index++)
            {
                NpcRescueCorpseEntry entry = entries[index];
                string name = string.IsNullOrEmpty(entry.CreatureName)
                    ? entry.SourceBlueprint
                    : entry.CreatureName;
                options[index] = (entry.FixedBlueprint ? "{{Y|[fixed corpse]}} " : "{{R|[procedural corpse]}} ")
                    + name + " {{y|— " + (entry.SourceBlueprint ?? "no blueprint")
                    + " — " + ShortId(entry.SourceId) + " — " + entry.Location + "}}";
            }

            int selected = Pick(
                "Corpse Evidence",
                "Yellow fixed-blueprint corpses and red procedural corpses create a new object. "
                    + "The corpse itself is only evidence and is never consumed.",
                options);
            if (selected < 0)
            {
                return;
            }

            NpcRescueCorpseEntry corpse = entries[selected];
            string risk = corpse.FixedBlueprint
                ? "{{Y|Partial reconstruction: fixed blueprint.}}"
                : "{{R|INCOMPLETE procedural reconstruction.}}";
            string detail = risk
                + "\nCreature: " + (corpse.CreatureName ?? "unknown")
                + "\nSourceBlueprint: " + (corpse.SourceBlueprint ?? "missing")
                + "\nSourceID: " + (corpse.SourceId ?? "missing")
                + "\nEvidence location: " + corpse.Location
                + (string.IsNullOrEmpty(corpse.DeathReason)
                    ? string.Empty
                    : "\nDeath reason: " + corpse.DeathReason)
                + "\n\nA new object will be generated. Random traits and runtime state may differ; "
                + "default gear, quest items, and merchant inventory may duplicate. The corpse is not consumed, "
                + "and quest steps are not repaired. Duplicate checks cannot see unloaded disk zones."
                + "\n\nContinue to reconstruction confirmation?";
            if (Popup.ShowYesNo(detail) != DialogResult.Yes)
            {
                return;
            }
            if (!corpse.FixedBlueprint
                && Popup.ShowYesNo(
                    "{{R|Final confirmation: this procedural NPC cannot be reconstructed exactly.}}\n\n"
                    + "Create a new object from '" + corpse.SourceBlueprint
                    + "' and reuse the corpse SourceID when available?") != DialogResult.Yes)
            {
                return;
            }

            ShowResult(NpcRescueRestorer.RebuildFromCorpse(corpse));
        }

        private static void RecreateBlueprint()
        {
            string query = AskSearch(
                "Search fixed proper-name NPC blueprints. Leave blank to show every eligible quest giver, "
                + "named restocking merchant, or fixed conversation NPC.");
            if (query == null)
            {
                return;
            }

            List<GameObjectBlueprint> entries = NpcRescueScanner.ScanFixedBlueprints(query);
            if (!CheckResults(entries.Count, "fixed NPC blueprint", query))
            {
                return;
            }

            string[] options = new string[entries.Count];
            for (int index = 0; index < entries.Count; index++)
            {
                options[index] = "{{R|[UNSAFE]}} " + NpcRescueScanner.SafeBlueprintDisplayName(entries[index])
                    + " {{y|— " + entries[index].Name + "}}";
            }

            int selected = Pick(
                "[UNSAFE] Fixed NPC Blueprints",
                "Every entry creates a new object. Loaded/Vault/graveyard duplicates are rejected, but an original "
                    + "inside an unloaded disk zone is invisible to this scan.",
                options);
            if (selected < 0)
            {
                return;
            }

            GameObjectBlueprint blueprint = entries[selected];
            if (Popup.ShowYesNo(
                "{{R|UNSAFE blueprint recreation}}\n\n"
                + "Name: " + NpcRescueScanner.SafeBlueprintDisplayName(blueprint)
                + "\nBlueprint: " + blueprint.Name
                + "\n\nNot found does not mean dead. Continuing may create a second NPC, duplicate default "
                + "inventory or quest items, and will not repair quest state. Continue?") != DialogResult.Yes)
            {
                return;
            }
            if (Popup.ShowYesNo(
                "{{R|Final confirmation}}\n\nCreate a brand-new '" + blueprint.Name
                + "' beside the player now?") != DialogResult.Yes)
            {
                return;
            }
            ShowResult(NpcRescueRestorer.RecreateFixedBlueprint(blueprint));
        }

        private static void ShowHelp()
        {
            Popup.Show(
                "{{W|NPC Rescue evidence order}}\n\n"
                + "{{G|Green — Rescue Vault:}} exact original object, saved in the vanilla CachedObjects dictionary.\n"
                + "{{C|Cyan — living locate/recall:}} existing object in loaded or in-memory cached zones.\n"
                + "{{Y|Yellow — graveyard/certain corpse paths:}} original after Destroy, or a new fixed-blueprint object.\n"
                + "{{R|Red — procedural corpse/manual blueprint:}} new object with incomplete identity and duplicate risk.\n\n"
                + "The safety net captures future deaths only when both the gameplay master and 'Enable NPC Rescue "
                + "safety net' are active. It protects player-led companions, quest givers (including role-name NPCs), named restocking "
                + "merchants, and fixed proper-name conversation NPCs; ordinary creatures and unrelated legendary "
                + "enemies are not archived.\n\n"
                + "Death-time drops remain at the death site. NPC Rescue never rolls back quests, achievements, XP, "
                + "reputation, or crime; use vanilla questdebug separately when needed.\n\n"
                + "{{Y|Before uninstalling QudTweaker, restore every Vault NPC you want to keep.}} Vanilla can deserialize "
                + "the cached original objects without this mod, but only this menu recognizes and releases the prefixed entries.");
        }

        private static int Pick(string title, string intro, string[] options)
        {
            int selected = Popup.PickOption(
                Title: title,
                Intro: intro,
                Options: options,
                MaxWidth: 78,
                AllowEscape: true);
            return selected >= 0 && selected < options.Length ? selected : -1;
        }

        private static string AskSearch(string prompt)
        {
            string query = Popup.AskString(
                prompt,
                Default: string.Empty,
                MaxLength: 100,
                ReturnNullForEscape: true);
            return query?.Trim();
        }

        private static bool CheckResults(int count, string noun, string query)
        {
            if (count == 0)
            {
                Popup.Show(
                    "No " + noun + " matched '" + (query ?? string.Empty)
                    + "'. This scan does not thaw unloaded disk zones.");
                return false;
            }
            if (count > MenuResultLimit)
            {
                Popup.Show(
                    "That search matched " + count + " " + noun
                    + " entries. Narrow the search to " + MenuResultLimit
                    + " or fewer before opening the selection list.");
                return false;
            }
            return true;
        }

        private static string ObjectSuffix(GameObject obj)
        {
            return " {{y|— " + (obj?.Blueprint ?? "no blueprint")
                + " — " + ShortId(NpcRescueRuntime.ObjectId(obj)) + "}}";
        }

        private static string ObjectDetail(GameObject obj, string source)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Name: " + NpcRescueRuntime.DisplayName(obj));
            text.AppendLine("Blueprint: " + NpcRescueRuntime.Blueprint(obj));
            text.AppendLine("Object ID: " + NpcRescueRuntime.ObjectId(obj));
            text.AppendLine("Source: " + source);
            text.Append("GameUnique: ").Append(obj?.GetPart<GameUnique>() != null ? "yes" : "no");
            return text.ToString();
        }

        private static string ShortId(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return "no ID";
            }
            return id.Length <= 18 ? id : id.Substring(0, 18) + "…";
        }

        private static bool IsHostileToPlayer(GameObject obj)
        {
            try
            {
                return obj?.Brain != null
                    && The.Player != null
                    && obj.Brain.GetFeeling(The.Player) < 0;
            }
            catch
            {
                return false;
            }
        }

        private static void ShowResult(NpcRescueOperationResult result)
        {
            if (result == null)
            {
                Popup.ShowFail("NPC Rescue returned no operation result.");
            }
            else if (result.Success)
            {
                Popup.Show(result.Message);
            }
            else
            {
                Popup.ShowFail(result.Message);
            }
        }
    }
}
