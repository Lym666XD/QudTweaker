using System;
using HarmonyLib;
using XRL;
using XRL.Rules;

namespace QudTweaker
{
    /// <summary>
    /// Thins only successful rolls made by the ordinary psychic-hunter zone system.
    /// The original result (including the number of hunters) is otherwise left intact,
    /// so direct hunter creation paths and the original glimmer scaling are untouched.
    /// </summary>
    [HarmonyPatch(
        typeof(PsychicHunterSystem),
        nameof(PsychicHunterSystem.GetNumPsychicHunters),
        new Type[] { typeof(int) })]
    internal static class EsperHunterEncounterChancePatch
    {
        [HarmonyPostfix]
        private static void Postfix(ref int __result)
        {
            try
            {
                if (__result <= 0 || !QudTweakerFeatureGate.CanRun(true))
                {
                    return;
                }

                int percent = QudTweakerOptions.EsperHunterEncounterPercent;
                if (percent >= 100)
                {
                    return;
                }
                if (percent <= 0 || Stat.Random(1, 100) > percent)
                {
                    __result = 0;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "esper-hunter-encounter-runtime",
                    "Esper-hunter encounter thinning failed open; the original nonzero hunter roll was retained.",
                    exception);
            }
        }
    }
}
