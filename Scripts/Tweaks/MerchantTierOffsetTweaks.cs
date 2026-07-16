using System;
using HarmonyLib;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    [HarmonyPatch(
        typeof(GameObject),
        nameof(GameObject.EquipFromPopulationTable),
        new Type[]
        {
            typeof(string),
            typeof(int),
            typeof(Action<GameObject>),
            typeof(string),
            typeof(bool),
            typeof(bool)
        })]
    internal static class MerchantTierOffsetPatch
    {
        private static readonly string[] TierWares =
        {
            null,
            "Tier1Wares",
            "Tier2Wares",
            "Tier3Wares",
            "Tier4Wares",
            "Tier5Wares",
            "Tier6Wares",
            "Tier7Wares",
            "Tier8Wares"
        };

        [HarmonyPrefix]
        private static void Prefix(
            GameObject __instance,
            ref string Table,
            string Context)
        {
            try
            {
                if (!QudTweakerOptions.MasterEnabled
                    || __instance == null
                    || !IsStockContext(Context)
                    || __instance.GetPart<GenericInventoryRestocker>() == null)
                {
                    return;
                }

                int offset = QudTweakerOptions.MerchantTierOffset;
                if (offset <= 0 || !TryGetTier(Table, out int tier))
                {
                    return;
                }

                offset = Math.Min(offset, 7);
                Table = TierWares[Math.Min(8, tier + offset)];
            }
            catch (Exception ex)
            {
                QudTweakerLog.WarnOnce(
                    "merchant.tier-offset.failure",
                    "Merchant tier offset failed open; the original population table was used.",
                    ex);
            }
        }

        private static bool IsStockContext(string context)
        {
            return context == "Stock" || context == "Restock";
        }

        private static bool TryGetTier(string table, out int tier)
        {
            tier = 0;
            if (table == null
                || table.Length != 10
                || !table.StartsWith("Tier", StringComparison.Ordinal)
                || !table.EndsWith("Wares", StringComparison.Ordinal))
            {
                return false;
            }

            char digit = table[4];
            if (digit < '1' || digit > '8')
            {
                return false;
            }

            tier = digit - '0';
            return true;
        }
    }

    /// <summary>
    /// Opens one short-lived scope around GenericInventoryRestocker.PerformStock.
    /// The EquipFromPopulationTable patch below uses the scope to append the
    /// luxury table after the first normal stock table has completed. This keeps
    /// the generated objects inside the vanilla PerformStock snapshot/stock-tag
    /// workflow while avoiding duplicate additions for merchants with multiple
    /// base or hero tables.
    /// </summary>
    [HarmonyPatch(
        typeof(GenericInventoryRestocker),
        nameof(GenericInventoryRestocker.PerformStock),
        new Type[] { typeof(bool), typeof(bool) })]
    internal static class MerchantFixedStockCyclePatch
    {
        [HarmonyPrefix]
        private static void Prefix(
            GenericInventoryRestocker __instance,
            out MerchantFixedStockCoordinator.StockCycle __state)
        {
            __state = MerchantFixedStockCoordinator.Begin(__instance);
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(
            Exception __exception,
            MerchantFixedStockCoordinator.StockCycle __state)
        {
            MerchantFixedStockCoordinator.End(__state);
            return __exception;
        }
    }

    [HarmonyPatch(
        typeof(GameObject),
        nameof(GameObject.EquipFromPopulationTable),
        new Type[]
        {
            typeof(string),
            typeof(int),
            typeof(Action<GameObject>),
            typeof(string),
            typeof(bool),
            typeof(bool)
        })]
    internal static class MerchantFixedStockEquipPatch
    {
        [HarmonyPrefix]
        private static void Prefix(
            GameObject __instance,
            string Table,
            string Context,
            out bool __state)
        {
            __state = MerchantFixedStockCoordinator.ShouldAppendAfter(
                __instance,
                Table,
                Context);
        }

        [HarmonyPostfix]
        private static void Postfix(
            GameObject __instance,
            int ZoneTier,
            Action<GameObject> Process,
            string Context,
            bool NoStack,
            bool Silent,
            bool __state)
        {
            if (!__state)
            {
                return;
            }

            MerchantFixedStockCoordinator.Append(
                __instance,
                ZoneTier,
                Process,
                Context,
                NoStack,
                Silent);
        }
    }

    internal static class MerchantFixedStockCoordinator
    {
        internal const string FixedLuxuryMerchantStockTable =
            "QudTweakerFixedLuxuryMerchantStock";

        [ThreadStatic]
        private static StockCycle ActiveCycle;

        [ThreadStatic]
        private static bool AddingFixedLuxuryStock;

        internal sealed class StockCycle
        {
            internal StockCycle Previous;
            internal GameObject Merchant;
            internal bool Appended;
        }

        internal static StockCycle Begin(GenericInventoryRestocker restocker)
        {
            StockCycle cycle = new StockCycle
            {
                Previous = ActiveCycle
            };
            ActiveCycle = cycle;

            try
            {
                if (!AddingFixedLuxuryStock
                    && restocker != null
                    && restocker.ParentObject != null
                    && !restocker.ParentObject.IsTemporary
                    && IsEligibleLuxuryMerchant(restocker.ParentObject)
                    && QudTweakerFeatureGate.CanRun(
                        QudTweakerOptions.MerchantFixedStockEnabled))
                {
                    cycle.Merchant = restocker.ParentObject;
                }
            }
            catch (Exception ex)
            {
                QudTweakerLog.WarnOnce(
                    "merchant.fixed-stock.eligibility-failure",
                    "Fixed luxury merchant stock eligibility failed open; no fixed stock was appended for this stock cycle.",
                    ex);
            }

            return cycle;
        }

        private static bool IsEligibleLuxuryMerchant(GameObject merchant)
        {
            if (merchant == null)
            {
                return false;
            }

            if (merchant.HasProperName || merchant.IsHero())
            {
                return true;
            }

            GameObjectBlueprint blueprint = merchant.GetBlueprint(false);
            return blueprint != null
                && (blueprint.Name == "DromadTrader"
                    || blueprint.InheritsFrom("DromadTrader"));
        }

        internal static void End(StockCycle cycle)
        {
            if (cycle == null)
            {
                return;
            }

            if (ReferenceEquals(ActiveCycle, cycle))
            {
                ActiveCycle = cycle.Previous;
            }
        }

        internal static bool ShouldAppendAfter(
            GameObject merchant,
            string table,
            string context)
        {
            try
            {
                StockCycle cycle = ActiveCycle;
                if (cycle == null
                    || cycle.Appended
                    || AddingFixedLuxuryStock
                    || !ReferenceEquals(cycle.Merchant, merchant)
                    || (context != "Stock" && context != "Restock"))
                {
                    return false;
                }

                // If another source already put our table into this stock cycle,
                // count that call rather than appending the same package twice.
                if (string.Equals(
                    table,
                    FixedLuxuryMerchantStockTable,
                    StringComparison.Ordinal))
                {
                    cycle.Appended = true;
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                QudTweakerLog.WarnOnce(
                    "merchant.fixed-stock.eligibility-failure",
                    "Fixed luxury merchant stock eligibility failed open; no fixed stock was appended for this call.",
                    ex);
                return false;
            }
        }

        internal static void Append(
            GameObject merchant,
            int zoneTier,
            Action<GameObject> process,
            string context,
            bool noStack,
            bool silent)
        {
            StockCycle cycle = ActiveCycle;
            if (cycle == null
                || cycle.Appended
                || AddingFixedLuxuryStock
                || !ReferenceEquals(cycle.Merchant, merchant))
            {
                return;
            }

            // Mark the cycle before recursing so a failure cannot cause a later
            // base/hero table to retry and unexpectedly generate two packages.
            cycle.Appended = true;
            AddingFixedLuxuryStock = true;
            try
            {
                merchant.EquipFromPopulationTable(
                    FixedLuxuryMerchantStockTable,
                    zoneTier,
                    process,
                    context,
                    noStack,
                    silent);
            }
            catch (Exception ex)
            {
                QudTweakerLog.WarnOnce(
                    "merchant.fixed-stock.append-failure",
                    "Fixed luxury merchant stock failed open; the merchant kept its original stock.",
                    ex);
            }
            finally
            {
                AddingFixedLuxuryStock = false;
            }
        }
    }
}
