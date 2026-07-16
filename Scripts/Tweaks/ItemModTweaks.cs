using System;
using HarmonyLib;
using XRL;
using XRL.Rules;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Tinkering;

namespace QudTweaker
{
    [HarmonyPatch(typeof(ItemModding), nameof(ItemModding.ModKey), new Type[] { typeof(GameObject) })]
    internal static class ItemModSlotsPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameObject Object, ref string __result)
        {
            string originalResult = __result;
            try
            {
                if (!QudTweakerOptions.MasterEnabled
                    || !QudTweakerOptions.ItemModsEnabled
                    || Object == null)
                {
                    return;
                }

                bool relicLike = IsRelicLike(Object);
                int maximum = Math.Max(
                    RuleSettings.MAXIMUM_ITEM_MODS,
                    QudTweakerOptions.MaxItemMods);
                if (QudTweakerOptions.RelicModsEnabled && relicLike)
                {
                    maximum = Math.Max(1, maximum - RelicTierPenalty(Object.GetTier()));
                }

                if (Object.GetModificationSlotsUsed() >= maximum)
                {
                    __result = null;
                    return;
                }

                if (IsUsableModKey(__result))
                {
                    return;
                }

                string key = Object.GetPropertyOrTag("Mods");
                if (IsUsableModKey(key))
                {
                    __result = key;
                    return;
                }

                if (!QudTweakerOptions.RelicModsEnabled || !relicLike)
                {
                    return;
                }

                if (Object.HasPart<NoDamage>() || Object.HasPart<NoDamageExcept>() || Object.IsNatural())
                {
                    return;
                }

                __result = FindBlueprintModKey(Object) ?? FindArmorFallbackModKey(Object);
            }
            catch (Exception ex)
            {
                __result = originalResult;
                QudTweakerLog.WarnOnce(
                    "item-mods.mod-key.failure",
                    "Expanded item modification eligibility failed open; the original ModKey result was preserved.",
                    ex);
            }
        }

        internal static bool IsUsableModKey(string key)
        {
            return !string.IsNullOrEmpty(key)
                && !string.Equals(key, "None", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsRelicLike(GameObject item)
        {
            return item.HasStringProperty("RelicName")
                || item.GetIntProperty("Renamed") > 0
                || item.HasPart<OriginalItemType>();
        }

        internal static bool UsesExpandedEligibility(GameObject item)
        {
            if (item == null)
            {
                return false;
            }
            return item.GetModificationSlotsUsed() >= RuleSettings.MAXIMUM_ITEM_MODS
                || (QudTweakerOptions.RelicModsEnabled
                    && IsRelicLike(item)
                    && !IsUsableModKey(item.GetPropertyOrTag("Mods")));
        }

        internal static bool IsVanillaModificationPart(string partName)
        {
            Type partType = ModManager.ResolveType("XRL.World.Parts." + partName);
            return partType != null && partType.Assembly == typeof(GameObject).Assembly;
        }

        private static int RelicTierPenalty(int tier)
        {
            if (tier >= 7)
            {
                return 2;
            }
            if (tier >= 4)
            {
                return 1;
            }
            return 0;
        }

        private static string FindBlueprintModKey(GameObject item)
        {
            GameObjectBlueprint blueprint = item.GetBlueprint(false);
            while (blueprint != null)
            {
                string key = blueprint.GetPropertyOrTag("Mods");
                if (IsUsableModKey(key))
                {
                    return key;
                }

                blueprint = blueprint.ShallowParent;
            }

            return null;
        }

        private static string FindArmorFallbackModKey(GameObject item)
        {
            Armor armor = item.GetPart<Armor>();
            if (armor == null)
            {
                return null;
            }

            string baseBlueprint;
            switch (armor.WornOn)
            {
                case "Body":
                    baseBlueprint = "BaseArmor";
                    break;
                case "Head":
                    baseBlueprint = "BaseHelmet";
                    break;
                case "Face":
                    baseBlueprint = "BaseMask";
                    break;
                case "Back":
                    baseBlueprint = "BaseCloak";
                    break;
                case "Arm":
                    baseBlueprint = "BaseBracelet";
                    break;
                case "Hands":
                    baseBlueprint = IsMetalGauntletRelicBase(item.Blueprint)
                        ? "BaseGauntlet"
                        : "BaseGlove";
                    break;
                case "Feet":
                    baseBlueprint = "BaseBoot";
                    break;
                default:
                    return null;
            }

            GameObjectBlueprint blueprint = GameObjectFactory.Factory.GetBlueprintIfExists(baseBlueprint);
            string key = blueprint?.GetPropertyOrTag("Mods");
            return IsUsableModKey(key) ? key : null;
        }

        private static bool IsMetalGauntletRelicBase(string blueprint)
        {
            return blueprint == "BaseTierHands3_AV"
                || blueprint == "BaseTierHands4_AV"
                || blueprint == "BaseTierHands5_AV";
        }
    }

    [HarmonyPatch(
        typeof(ItemModding),
        nameof(ItemModding.ModAppropriate),
        new Type[] { typeof(GameObject), typeof(TinkerData), typeof(string) })]
    internal static class ExpandedItemModVanillaTypePatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameObject Object, TinkerData ModData, ref bool __result)
        {
            try
            {
                if (!__result
                    || !QudTweakerFeatureGate.CanRun(QudTweakerOptions.ItemModsEnabled)
                    || Object == null
                    || ModData == null)
                {
                    return;
                }

                if (!ItemModSlotsPatch.UsesExpandedEligibility(Object))
                {
                    return;
                }

                if (!ItemModSlotsPatch.IsVanillaModificationPart(ModData.PartName))
                {
                    __result = false;
                    QudTweakerLog.WarnOnce(
                        "item-mods-nonvanilla-" + (ModData.PartName ?? "unknown"),
                        "QudTweaker did not use its expanded eligibility to install non-vanilla modification part '"
                            + (ModData.PartName ?? "unknown") + "'.");
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "item-mods-vanilla-type-check",
                    "Could not verify a modification part's assembly; the original eligibility result was preserved.",
                    exception);
            }
        }
    }

    [HarmonyPatch(
        typeof(ItemModding),
        nameof(ItemModding.ModificationApplicable),
        new Type[] { typeof(string), typeof(GameObject), typeof(GameObject), typeof(string) })]
    internal static class ExpandedItemModificationApplicableVanillaTypePatch
    {
        [HarmonyPostfix]
        private static void Postfix(string Name, GameObject Object, ref bool __result)
        {
            try
            {
                if (!__result
                    || !QudTweakerFeatureGate.CanRun(QudTweakerOptions.ItemModsEnabled)
                    || !ItemModSlotsPatch.UsesExpandedEligibility(Object))
                {
                    return;
                }

                if (!ItemModSlotsPatch.IsVanillaModificationPart(Name))
                {
                    __result = false;
                    QudTweakerLog.WarnOnce(
                        "item-mods-nonvanilla-applicable-" + (Name ?? "unknown"),
                        "QudTweaker did not expose non-vanilla modification part '"
                            + (Name ?? "unknown") + "' through expanded item eligibility.");
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "item-mods-vanilla-applicable-check",
                    "Could not verify a modification part's assembly; the original applicability result was preserved.",
                    exception);
            }
        }
    }
}
