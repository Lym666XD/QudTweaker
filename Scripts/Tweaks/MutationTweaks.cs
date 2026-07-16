using System;
using HarmonyLib;
using Qud.UI;
using XRL.UI.Framework;
using XRL.World.Parts.Mutation;

namespace QudTweaker
{
    [HarmonyPatch(typeof(BaseMutation), nameof(BaseMutation.GetMaxLevel), new Type[0])]
    internal static class MutationAbsoluteMaximumPatch
    {
        [HarmonyPostfix]
        private static void Postfix(BaseMutation __instance, ref int __result)
        {
            try
            {
                if (!QudTweakerFeatureGate.CanRun(QudTweakerOptions.MutationLevelEnabled)
                    || __instance?.ParentObject == null
                    || !__instance.ParentObject.IsOriginalPlayerBody()
                    || __result != 10)
                {
                    return;
                }
                __result = Math.Max(10, QudTweakerOptions.MutationMaxLevel);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "mutation-absolute-cap",
                    "Mutation maximum-level adjustment failed open; the original maximum remains active.",
                    exception);
            }
        }
    }

    [HarmonyPatch(typeof(BaseMutation), nameof(BaseMutation.GetMutationCap), new Type[0])]
    internal static class MutationCharacterLevelCapPatch
    {
        [HarmonyPostfix]
        private static void Postfix(BaseMutation __instance, ref int __result)
        {
            try
            {
                if (!QudTweakerFeatureGate.CanRun(QudTweakerOptions.MutationLevelEnabled)
                    || __instance?.ParentObject == null
                    || !__instance.ParentObject.IsOriginalPlayerBody())
                {
                    return;
                }

                string mode = QudTweakerOptions.MutationLevelCapMode;
                if (mode.Equals("Disabled", StringComparison.OrdinalIgnoreCase)
                    || mode.Equals("Off", StringComparison.OrdinalIgnoreCase))
                {
                    __result = int.MaxValue;
                }
                else if (mode.Equals("Relaxed", StringComparison.OrdinalIgnoreCase))
                {
                    int relaxed = __instance.ParentObject.Stat("Level") + 1;
                    __result = Math.Max(__result, relaxed);
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "mutation-character-cap",
                    "Mutation character-level cap adjustment failed open; the original cap remains active.",
                    exception);
            }
        }
    }

    [HarmonyPatch(
        typeof(CharacterStatusScreen),
        nameof(CharacterStatusScreen.HandleHighlightMutation),
        new Type[] { typeof(FrameworkDataElement) })]
    internal static class MutationRankDisplayPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CharacterStatusScreen __instance, FrameworkDataElement element)
        {
            try
            {
                if (!QudTweakerFeatureGate.CanRun(QudTweakerOptions.MutationLevelEnabled)
                    || __instance == null
                    || !(element is CharacterMutationLineData line)
                    || line.mutation == null
                    || !line.mutation.ShouldShowLevel())
                {
                    return;
                }

                __instance.mutationRankText?.SetText(
                    "{{G|RANK " + line.mutation.GetUIDisplayLevel() + "/" + line.mutation.GetMaxLevel() + "}}");
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "mutation-rank-display",
                    "Could not replace the modern character screen's hard-coded mutation rank maximum.",
                    exception);
            }
        }
    }
}
