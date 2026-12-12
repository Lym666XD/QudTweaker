using System;
using HarmonyLib;
using XRL.World;

namespace QudTweaker
{
    /// <summary>
    /// Scales the points the player character gains at each level-up. Vanilla
    /// Leveler.LevelUp asks GetLevelUpPointsEvent.GetFor for the final amounts after
    /// every part has adjusted them, so a postfix sees the same numbers the level-up
    /// applies. Companions level through the same path and are left unchanged.
    /// </summary>
    [HarmonyPatch(typeof(GetLevelUpPointsEvent), nameof(GetLevelUpPointsEvent.GetFor))]
    internal static class LevelUpPointsMultiplierPatch
    {
        [HarmonyPostfix]
        private static void Postfix(
            GameObject Actor,
            ref int HitPoints,
            ref int SkillPoints,
            ref int MutationPoints,
            ref int AttributePoints)
        {
            try
            {
                if (!QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.LevelUpPointsEnabled, Actor))
                {
                    return;
                }

                double multiplier = QudTweakerOptions.LevelUpPointsMultiplier;
                if (double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier <= 1.0)
                {
                    return;
                }

                HitPoints = Scale(HitPoints, multiplier);
                SkillPoints = Scale(SkillPoints, multiplier);
                MutationPoints = Scale(MutationPoints, multiplier);
                AttributePoints = Scale(AttributePoints, multiplier);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "level-up-points",
                    "Level-up points multiplier failed open; the original level-up amounts were kept.",
                    exception);
            }
        }

        private static int Scale(int value, double multiplier)
        {
            if (value <= 0)
            {
                return value;
            }
            double scaled = Math.Floor(value * multiplier + 0.5);
            return scaled >= int.MaxValue ? int.MaxValue : (int)scaled;
        }
    }

    /// <summary>
    /// GetLostChanceEvent returns the percentage by which the base chance of getting
    /// lost on the world map is reduced (vanilla caps it at 95). TerrainTravel computes
    /// LostChance * (100 - reduction) / 100, so a full 100% reduction means the player
    /// never gets lost. Overland encounters are a separate system and are unaffected.
    /// </summary>
    [HarmonyPatch(typeof(GetLostChanceEvent), nameof(GetLostChanceEvent.GetFor))]
    internal static class NeverGetLostPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameObject Actor, ref int __result)
        {
            try
            {
                if (QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.NeverGetLostEnabled, Actor))
                {
                    __result = 100;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "never-get-lost",
                    "Never-get-lost failed open; the original chance of getting lost was kept.",
                    exception);
            }
        }
    }
}
