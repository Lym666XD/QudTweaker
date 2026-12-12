using System;
using System.Reflection;
using HarmonyLib;
using XRL;
using XRL.World;
using XRL.World.Tinkering;

namespace QudTweaker
{
    [HarmonyPatch(
        typeof(GlobalConfig),
        nameof(GlobalConfig.GetBoolSetting),
        new Type[] { typeof(string), typeof(bool) })]
    internal static class IncludeModificationBitsPatch
    {
        private const string IncludeModBitsSetting = "IncludeModBitsInItemBits";

        [HarmonyPostfix]
        private static void Postfix(string Name, ref bool __result)
        {
            try
            {
                if (Name == IncludeModBitsSetting
                    && QudTweakerOptions.MasterEnabled
                    && QudTweakerOptions.DisassemblyEnabled
                    && QudTweakerOptions.IncludeModBits)
                {
                    __result = true;
                }
            }
            catch (Exception ex)
            {
                QudTweakerLog.WarnOnce(
                    "disassembly.mod-bits.failure",
                    "Including modification bits failed open; the game's GlobalConfig result was preserved.",
                    ex);
            }
        }
    }

    [HarmonyPatch]
    internal static class DisassemblyBitChancePatch
    {
        // Disassembly.Continue calls GetFor(Actor, Item, Type, BaseRating, Bonus, ref Interrupt,
        // PsychometryApplied, Interruptable) up to 2.0.211, and the 7-parameter
        // GetFor(Actor, Item, Type, BaseRating, Bonus, ref Interrupt, Interruptable) from
        // 2.0.213 (Diaspora). Both return the bonus added to the base bit chance.
        // compat-optional: up to 2.0.211
        private static readonly MethodInfo LegacyTarget = AccessTools.Method(
            typeof(GetTinkeringBonusEvent),
            "GetFor",
            new Type[]
            {
                typeof(GameObject), typeof(GameObject), typeof(string), typeof(int), typeof(int),
                typeof(bool).MakeByRefType(), typeof(bool), typeof(bool)
            });

        // compat-optional: 2.0.213 and later
        private static readonly MethodInfo ModernTarget = LegacyTarget == null
            ? AccessTools.Method(
                typeof(GetTinkeringBonusEvent),
                "GetFor",
                new Type[]
                {
                    typeof(GameObject), typeof(GameObject), typeof(string), typeof(int), typeof(int),
                    typeof(bool).MakeByRefType(), typeof(bool)
                })
            : null;

        internal static MethodInfo Target
        {
            get { return LegacyTarget ?? ModernTarget; }
        }

        private static bool Prepare()
        {
            return Target != null;
        }

        private static MethodBase TargetMethod()
        {
            return Target;
        }

        [HarmonyPostfix]
        private static void Postfix(
            GameObject Actor,
            string Type,
            int BaseRating,
            ref int __result)
        {
            try
            {
                if (!QudTweakerOptions.MasterEnabled
                    || !QudTweakerOptions.DisassemblyEnabled
                    || Actor?.IsOriginalPlayerBody() != true
                    || !string.Equals(Type, "Disassemble", StringComparison.Ordinal))
                {
                    return;
                }

                int requested = Math.Max(0, Math.Min(100, QudTweakerOptions.DisassemblyBitChance));
                // Continue() initializes the base chance and dispatches the original
                // tinkering/toolbox event before adding this result. Raise that result
                // only as needed, preserving event side effects and interruption.
                __result = Math.Max(__result, requested - BaseRating);
            }
            catch (Exception ex)
            {
                QudTweakerLog.WarnOnce(
                    "disassembly.bit-chance.failure",
                    "Disassembly bit chance failed open; the original tinkering bonus remains active.",
                    ex);
            }
        }
    }
}
