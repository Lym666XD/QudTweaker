using System;
using HarmonyLib;
using Qud.UI;
using XRL;
using XRL.Rules;
using XRL.UI;
using XRL.UI.Framework;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Tinkering;

namespace QudTweaker
{
    internal enum ItemModificationRisk
    {
        Vanilla,
        CrossType,
        Dangerous,
        Blocked
    }

    internal static class UnsafeItemModSupport
    {
        [ThreadStatic]
        private static int _collectionDepth;

        [ThreadStatic]
        private static int _suppressionDepth;

        internal static bool CollectionBypassActive => _collectionDepth > 0 && _suppressionDepth == 0;

        internal static bool AnyUnsafeOptionEnabled =>
            QudTweakerFeatureGate.CanRun(QudTweakerOptions.ItemModsEnabled)
            && (QudTweakerOptions.CrossTypeItemModsEnabled
                || QudTweakerOptions.DangerousItemModsEnabled);

        internal static void EnterCollection()
        {
            _collectionDepth++;
        }

        internal static void ExitCollection()
        {
            if (_collectionDepth > 0)
            {
                _collectionDepth--;
            }
        }

        private static void EnterSuppression()
        {
            _suppressionDepth++;
        }

        private static void ExitSuppression()
        {
            if (_suppressionDepth > 0)
            {
                _suppressionDepth--;
            }
        }

        internal static bool IsTinkerAllowed(TinkerData data)
        {
            if (data == null || string.IsNullOrEmpty(data.PartName))
            {
                return false;
            }

            ModEntry entry;
            return ModificationFactory.ModsByPart.TryGetValue(data.PartName, out entry)
                && entry != null
                && entry.TinkerAllowed
                && ItemModSlotsPatch.IsVanillaModificationPart(data.PartName);
        }

        internal static bool MeetsHardPrerequisites(
            string partName,
            GameObject item,
            GameObject actor,
            string modKey = null)
        {
            if (string.IsNullOrEmpty(partName)
                || item == null
                || !ItemModSlotsPatch.IsVanillaModificationPart(partName))
            {
                return false;
            }

            string effectiveKey = modKey ?? ItemModding.ModKey(item);
            if (!ItemModSlotsPatch.IsUsableModKey(effectiveKey)
                || item.HasPart(partName))
            {
                return false;
            }

            if (actor != null
                && actor.IsPlayerControlled()
                && !item.Understood())
            {
                return false;
            }

            // bool up to 2.0.211; bool? from 2.0.213, where null means no handler objected.
            return CanBeModdedEvent.Check(actor, item, partName) != false;
        }

        internal static ItemModificationRisk Classify(
            TinkerData data,
            GameObject item,
            GameObject actor)
        {
            if (data == null || item == null || !IsTinkerAllowed(data))
            {
                return ItemModificationRisk.Blocked;
            }

            string modKey = ItemModding.ModKey(item);
            if (!ItemModSlotsPatch.IsUsableModKey(modKey))
            {
                return ItemModificationRisk.Blocked;
            }

            bool categoryAllowed;
            bool specificallyApplicable;
            EnterSuppression();
            try
            {
                categoryAllowed = data.CanMod(modKey);
                specificallyApplicable = ItemModding.ModificationApplicable(
                    data.PartName,
                    item,
                    actor,
                    modKey);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "unsafe-item-mod-classification-" + (data.PartName ?? "unknown"),
                    "Could not classify an expanded item modification target; it was treated as blocked.",
                    exception);
                return ItemModificationRisk.Blocked;
            }
            finally
            {
                ExitSuppression();
            }

            if (categoryAllowed && specificallyApplicable)
            {
                return ItemModificationRisk.Vanilla;
            }
            if (specificallyApplicable)
            {
                return ItemModificationRisk.CrossType;
            }
            if (MeetsHardPrerequisites(data.PartName, item, actor, modKey))
            {
                return ItemModificationRisk.Dangerous;
            }
            return ItemModificationRisk.Blocked;
        }
    }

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

    [HarmonyPatch(typeof(TinkeringStatusScreen), nameof(TinkeringStatusScreen.UpdateViewFromData))]
    internal static class UnsafeItemModCollectionContextPatch
    {
        [HarmonyPrefix]
        private static void Prefix(out bool __state)
        {
            __state = UnsafeItemModSupport.AnyUnsafeOptionEnabled;
            if (__state)
            {
                UnsafeItemModSupport.EnterCollection();
            }
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception, bool __state)
        {
            if (__state)
            {
                UnsafeItemModSupport.ExitCollection();
            }
            return __exception;
        }
    }

    [HarmonyPatch(typeof(TinkerData), nameof(TinkerData.CanMod), new Type[] { typeof(string) })]
    internal static class CrossTypeTinkerDataPatch
    {
        [HarmonyPostfix]
        private static void Postfix(TinkerData __instance, ref bool __result)
        {
            if (__result
                || !UnsafeItemModSupport.CollectionBypassActive
                || !UnsafeItemModSupport.AnyUnsafeOptionEnabled)
            {
                return;
            }

            __result = UnsafeItemModSupport.IsTinkerAllowed(__instance);
        }
    }

    [HarmonyPatch(
        typeof(ItemModding),
        nameof(ItemModding.ModificationApplicable),
        new Type[] { typeof(string), typeof(GameObject), typeof(GameObject), typeof(string) })]
    internal static class DangerousItemModificationApplicabilityPatch
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(
            string Name,
            GameObject Object,
            GameObject Actor,
            string Key,
            ref bool __result)
        {
            if (__result
                || !UnsafeItemModSupport.CollectionBypassActive
                || !QudTweakerFeatureGate.CanRun(QudTweakerOptions.ItemModsEnabled)
                || !QudTweakerOptions.DangerousItemModsEnabled)
            {
                return;
            }

            __result = UnsafeItemModSupport.MeetsHardPrerequisites(
                Name,
                Object,
                Actor,
                Key);
        }
    }

    [HarmonyPatch(typeof(TinkeringLine), nameof(TinkeringLine.setData), new Type[] { typeof(FrameworkDataElement) })]
    internal static class UnsafeItemModColorPatch
    {
        [HarmonyPostfix]
        private static void Postfix(FrameworkDataElement data, UITextSkin ___text)
        {
            try
            {
                if (!UnsafeItemModSupport.AnyUnsafeOptionEnabled
                    || ___text == null)
                {
                    return;
                }

                TinkeringLineData line = data as TinkeringLineData;
                if (line == null
                    || line.category
                    || line.mode != 1
                    || line.data == null
                    || line.modObject == null)
                {
                    return;
                }

                ItemModificationRisk risk = UnsafeItemModSupport.Classify(
                    line.data,
                    line.modObject,
                    The.Player);
                string marker;
                if (risk == ItemModificationRisk.CrossType)
                {
                    marker = " {{Y|[cross-type]}}";
                }
                else if (risk == ItemModificationRisk.Dangerous)
                {
                    marker = " {{R|[UNSAFE]}}";
                }
                else
                {
                    return;
                }

                ___text.SetText(
                    "    "
                    + line.modObject.DisplayName
                    + " [" + line.costString + "]"
                    + marker);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "unsafe-item-mod-color",
                    "Could not add a compatibility color marker to the tinkering list.",
                    exception);
            }
        }
    }

    [HarmonyPatch]
    internal static class DangerousItemModConfirmationPatch
    {
        private static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(TinkeringScreen),
                nameof(TinkeringScreen.PerformUITinkerMod),
                new Type[]
                {
                    typeof(GameObject), typeof(GameObject), typeof(TinkerData), typeof(BitCost),
                    typeof(IEvent), typeof(bool).MakeByRefType(),
                    typeof(System.Collections.Generic.List<GameObject>)
                });
        }

        [HarmonyPrefix]
        private static bool Prefix(
            GameObject GO,
            GameObject ModObject,
            TinkerData Data,
            ref bool didMod,
            ref bool __result)
        {
            try
            {
                if (!QudTweakerFeatureGate.CanRun(QudTweakerOptions.ItemModsEnabled)
                    || !QudTweakerOptions.DangerousItemModsEnabled
                    || UnsafeItemModSupport.Classify(Data, ModObject, GO)
                        != ItemModificationRisk.Dangerous)
                {
                    return true;
                }

                string itemName = ModObject?.DisplayNameOnlyStripped ?? "this item";
                string modName = Data?.DisplayName ?? "this modification";
                if (Popup.ShowYesNo(
                        "{{R|Dangerous incompatible modification}}"
                        + Environment.NewLine + Environment.NewLine
                        + "Apply " + modName + " to " + itemName + " anyway?"
                        + Environment.NewLine + Environment.NewLine
                        + "The modification's own compatibility check failed. It may throw an exception, consume ingredients or bits, do nothing, or leave the item partially modified.")
                    == DialogResult.Yes)
                {
                    return true;
                }

                didMod = false;
                __result = true;
                return false;
            }
            catch (Exception exception)
            {
                didMod = false;
                __result = true;
                QudTweakerLog.WarnOnce(
                    "unsafe-item-mod-confirmation",
                    "The dangerous modification confirmation failed closed; the modification was not attempted.",
                    exception);
                return false;
            }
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
