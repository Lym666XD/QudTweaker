using System;
using HarmonyLib;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    [HarmonyPatch(
        typeof(Brain),
        nameof(Brain.GetFeeling),
        new Type[] { typeof(GameObject) })]
    internal static class JoppaArgyveConvertPeacePatch
    {
        private const string ArgyveBlueprint = "Argyve";
        private const string ConvertBlueprint = "JoppaFarmerConvert";

        [HarmonyPostfix]
        private static void Postfix(Brain __instance, GameObject Object, ref int __result)
        {
            try
            {
                if (__result < 0
                    && IsProtectedPair(__instance?.ParentObject, Object)
                    && QudTweakerFeatureGate.CanRun(QudTweakerOptions.JoppaConvertPeaceEnabled))
                {
                    __result = 0;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "joppa-argyve-convert-peace",
                    "Argyve/Joppa convert peacekeeping failed open; the original feeling remained active.",
                    exception);
            }
        }

        private static bool IsProtectedPair(GameObject first, GameObject second)
        {
            if (first == null || second == null)
            {
                return false;
            }

            return (first.Blueprint == ArgyveBlueprint && second.Blueprint == ConvertBlueprint)
                || (first.Blueprint == ConvertBlueprint && second.Blueprint == ArgyveBlueprint);
        }
    }
}
