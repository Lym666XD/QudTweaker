using System;
using HarmonyLib;
using XRL.World;

namespace QudTweaker
{
    [HarmonyPatch(typeof(GameObject), nameof(GameObject.GetMaxCarriedWeight))]
    internal static class CarryCapacityPatch
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(GameObject __instance, ref int __result)
        {
            try
            {
                if (!QudTweakerOptions.MasterEnabled
                    || !QudTweakerOptions.CarryEnabled
                    || __instance == null
                    || !__instance.IsPlayer())
                {
                    return;
                }

                double multiplier = QudTweakerOptions.CarryMultiplier;
                if (double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier < 0.0)
                {
                    QudTweakerLog.WarnOnce(
                        "carry.multiplier.invalid",
                        "Ignored an invalid carry multiplier; vanilla carry capacity remains active.");
                    return;
                }

                double scaled = __result * multiplier;
                if (scaled >= int.MaxValue)
                {
                    __result = int.MaxValue;
                }
                else if (scaled <= 0.0)
                {
                    __result = 0;
                }
                else
                {
                    __result = (int)scaled;
                }
            }
            catch (Exception ex)
            {
                QudTweakerLog.WarnOnce(
                    "carry.multiplier.failure",
                    "Carry multiplier failed open; vanilla carry capacity remains active.",
                    ex);
            }
        }
    }
}
