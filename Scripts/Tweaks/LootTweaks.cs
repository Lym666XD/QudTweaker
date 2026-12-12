using System;
using HarmonyLib;
using XRL;
using XRL.Rules;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudTweaker
{
    [HarmonyPatch(typeof(RandomLoot), nameof(RandomLoot.HandleEvent), new Type[] { typeof(BeforeDeathRemovalEvent) })]
    internal static class ExtraMonsterLootPatch
    {
        // Marks a creature whose extra loot was already rolled during this death. The game
        // pools GameObject instances (GameObjectFactory.ObjectPool) and GameObject.Clear()
        // wipes IntProperty when an instance is recycled, so the marker never leaks to the
        // next creature built from the same instance, unlike a table keyed on the instance.
        private const string ProcessedProperty = "QudTweaker_ExtraLootRolled";

        [HarmonyPostfix]
        private static void Postfix(RandomLoot __instance, BeforeDeathRemovalEvent E)
        {
            try
            {
                if (!QudTweakerFeatureGate.CanRun(QudTweakerOptions.LootEnabled)
                    || __instance == null
                    || E == null)
                {
                    return;
                }

                GameObject dying = __instance.ParentObject;
                GameObject killer = E.Killer;
                if (!Eligible(dying, killer, E))
                {
                    return;
                }

                if (dying.GetIntProperty(ProcessedProperty) > 0)
                {
                    return;
                }
                dying.SetIntProperty(ProcessedProperty, 1);

                int baseTier = dying.HasIntProperty("RareLoot")
                    ? dying.GetIntProperty("RareLoot")
                    : dying.Stat("Level") / 5 + 1;
                int tier = Tier.Constrain(baseTier + QudTweakerOptions.LootTierOffset);

                if (Roll(QudTweakerOptions.ExtraCommonChance))
                {
                    AddDrop(dying, "Junk " + tier + "C", 0, E);
                }
                if (Roll(QudTweakerOptions.ExtraRareChance))
                {
                    AddDrop(dying, "Junk " + tier + "R", 100, E);
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "extra-monster-loot",
                    "Extra monster loot failed open; the original death and RandomLoot flow will continue.",
                    exception);
            }
        }

        private static bool Eligible(GameObject dying, GameObject killer, BeforeDeathRemovalEvent source)
        {
            if (dying == null
                || killer == null
                || source.Dying != dying
                || !GameObject.Validate(dying)
                || !dying.IsCreature
                || dying.IsPlayerControlled()
                || !killer.IsPlayerControlled()
                || dying.IsTemporary
                || dying.HasTagOrProperty("NoLoot")
                || dying.HasTagOrProperty("FugueCopy")
                || dying.HasTag("NoDropOnDeath")
                || dying.GetIntProperty("SuppressCorpseDrops") > 0
                || dying.IsMerchant()
                || dying.IsImportant())
            {
                return false;
            }
            return dying.GetDropInventory() != null;
        }

        private static bool Roll(double chance)
        {
            if (double.IsNaN(chance) || chance <= 0.0)
            {
                return false;
            }
            return chance >= 1.0 || Stat.Rnd.NextDouble() < chance;
        }

        private static void AddDrop(
            GameObject dying,
            string population,
            int bonusModChance,
            BeforeDeathRemovalEvent source)
        {
            GameObject item = PopulationManager.CreateOneFrom(
                population,
                null,
                bonusModChance,
                0,
                null,
                "Death");
            if (!GameObject.Validate(item) || !item.IsReal)
            {
                return;
            }

            IInventory inventory = dying.GetDropInventory();
            if (inventory == null)
            {
                item.Obliterate();
                return;
            }
            inventory.AddObjectToInventory(
                item,
                null,
                Silent: false,
                NoStack: false,
                FlushTransient: true,
                null,
                source);
            DroppedEvent.Send(dying, item);
        }
    }
}
