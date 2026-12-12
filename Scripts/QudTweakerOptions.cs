using System;
using System.Globalization;
using XRL.UI;

namespace QudTweaker
{
    internal static class QudTweakerOptions
    {
        public const string Prefix = "QudTweaker_";

        public static bool OptionsReady
        {
            get
            {
                try
                {
                    return Options.Bag != null;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool MasterEnabled => Yes("Enabled", false);
        public static bool StartingStatsEnabled => Yes("StartingStatsEnabled", false);
        public static bool ExperienceEnabled => Yes("XPEnabled", false);
        public static double ExperienceMultiplier => Double("XPMultiplier", 2.0, 0.0, 100.0);
        public static bool MinimumKillXPEnabled => Yes("MinimumKillXP", true);
        public static bool LevelUpPointsEnabled => Yes("LevelUpPointsEnabled", false);
        public static double LevelUpPointsMultiplier => Double("LevelUpPointsMultiplier", 2.0, 1.0, 10.0);
        public static bool NeverGetLostEnabled => Yes("NeverGetLost", false);
        public static bool CarryEnabled => Yes("CarryEnabled", false);
        public static double CarryMultiplier => Double("CarryMultiplier", 5.0, 1.0, 1000000.0);
        public static bool ItemModsEnabled => Yes("ItemModsEnabled", false);
        public static int MaxItemMods => Integer("MaxItemMods", 5, 3, 20);
        public static bool CrossTypeItemModsEnabled => Yes("CrossTypeItemModsEnabled", false);
        public static bool DangerousItemModsEnabled => Yes("DangerousItemModsEnabled", false);
        public static bool RelicModsEnabled => Yes("RelicModsEnabled", true);
        public static bool NonstandardCyberneticsSlotsEnabled => Yes("NonstandardCyberneticsSlotsEnabled", false);
        public static bool MerchantEnabled => Yes("MerchantEnabled", false);
        public static int MerchantTierOffset => Integer("MerchantTierOffset", 0, 0, 7);
        public static bool MerchantFixedStockEnabled => Yes("MerchantFixedStockEnabled", false);
        public static int MerchantRestockSpeedMultiplier => Integer("MerchantRestockSpeedMultiplier", 1, 1, 10);
        public static bool DisassemblyEnabled => Yes("DisassemblyEnabled", false);
        public static bool IncludeModBits => Yes("IncludeModBits", true);
        public static int DisassemblyBitChance => Integer("DisassemblyBitChance", 100, 0, 100);
        public static bool PropertyCrimeEnabled => Yes("PropertyCrimeEnabled", false);
        public static bool JoppaConvertPeaceEnabled => Yes("JoppaConvertPeaceEnabled", true);
        public static bool RecoilWithHostilesEnabled => Yes("RecoilWithHostilesEnabled", false);
        public static bool PreventPermanentStatSapEnabled => Yes("PreventPermanentStatSapEnabled", false);
        public static bool GarbageEnabled => Yes("GarbageEnabled", false);
        public static bool MutationLevelEnabled => Yes("MutationLevelEnabled", false);
        public static int MutationMaxLevel => Integer("MutationMaxLevel", 20, 10, 50);
        public static string MutationLevelCapMode => Text("MutationLevelCapMode", "Relaxed");
        public static int EsperHunterEncounterPercent => Integer("EsperHunterEncounterPercent", 100, 0, 100);
        public static bool MutationRerollEnabled => Yes("MutationRerollEnabled", false);
        public static bool HybridEnabled => Yes("HybridEnabled", false);
        public static bool LootEnabled => Yes("LootEnabled", false);
        public static bool ExtraEquipmentSlotsEnabled => Yes("ExtraEquipmentSlotsEnabled", false);
        public static int ExtraHands => Integer("ExtraHands", 0, 0, 4);
        public static int ExtraMissileWeapons => Integer("ExtraMissileWeapons", 0, 0, 4);
        public static int ExtraFloatingNearby => Integer("ExtraFloatingNearby", 0, 0, 2);
        public static int ExtraCompleteHeads => Integer("ExtraCompleteHeads", 0, 0, 1);
        public static int ExtraCompleteArmPairs => Integer("ExtraCompleteArmPairs", 0, 0, 1);
        public static int ExtraFeetPairs => Integer("ExtraFeetPairs", 0, 0, 1);
        public static int ExtraImplantableBacks => Integer("ExtraImplantableBacks", 0, 0, 1);
        public static int ExtraImplantableFaces => Integer("ExtraImplantableFaces", 0, 0, 1);
        public static bool NPCRescueEnabled => Yes("NPCRescueEnabled", false);
        public static bool DebugBindsEnabled => Yes("DebugBindsEnabled", false);

        public static double JournalChance => OptionsReady
            ? Integer("GarbageJournalChancePercent", 20, 0, 100) / 100.0
            : QudTweakerConfig.JournalChance;
        public static double ScrapChance => OptionsReady
            ? Integer("GarbageScrapChancePercent", 40, 0, 100) / 100.0
            : QudTweakerConfig.ScrapChance;
        public static double JunkChance => OptionsReady
            ? Integer("GarbageJunkChancePercent", 10, 0, 100) / 100.0
            : QudTweakerConfig.JunkChance;
        public static QudTweakerGarbageProbabilities GarbageProbabilities => QudTweakerConfig.GetGarbageProbabilities(
            JournalChance,
            ScrapChance,
            JunkChance);
        public static double ExtraCommonChance => QudTweakerConfig.ExtraCommonChance;
        public static double ExtraRareChance => QudTweakerConfig.ExtraRareChance;
        public static int LootTierOffset => Integer("LootTierOffset", 1, 0, 2);

        private static bool Yes(string suffix, bool defaultValue)
        {
            string value = Text(suffix, defaultValue ? "Yes" : "No");
            return value.Equals("Yes", StringComparison.OrdinalIgnoreCase)
                || value.Equals("True", StringComparison.OrdinalIgnoreCase)
                || value == "1";
        }

        private static int Integer(string suffix, int defaultValue, int minimum, int maximum)
        {
            int value;
            if (!int.TryParse(Text(suffix, defaultValue.ToString(CultureInfo.InvariantCulture)), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return defaultValue;
            }
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        private static double Double(string suffix, double defaultValue, double minimum, double maximum)
        {
            double value;
            if (!double.TryParse(Text(suffix, defaultValue.ToString(CultureInfo.InvariantCulture)), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || double.IsNaN(value)
                || double.IsInfinity(value))
            {
                return defaultValue;
            }
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        private static string Text(string suffix, string defaultValue)
        {
            if (!OptionsReady)
            {
                return defaultValue;
            }
            try
            {
                return Options.GetOption(Prefix + suffix, defaultValue) ?? defaultValue;
            }
            catch
            {
                return defaultValue;
            }
        }
    }
}
