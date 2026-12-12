using System;
using System.Collections.Generic;
using HarmonyLib;
using XRL.Core;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    /// <summary>
    /// XRLCore.XPMul is a global engine knob: vanilla Experience.HandleEvent(AwardXPEvent)
    /// applies it to every creature that receives XP, including Esper hunters that are
    /// awarded the player's total XP to match them, and companions. The multiplier must
    /// only change the player's own awards, so each AwardXPEvent handled by an Experience
    /// part records whether its owner is the player, and the getter patch below scales
    /// XPMul only while the innermost handler belongs to the player.
    /// </summary>
    [HarmonyPatch(typeof(Experience), nameof(Experience.HandleEvent), new Type[] { typeof(AwardXPEvent) })]
    internal static class ExperienceMultiplierScopePatch
    {
        [ThreadStatic]
        private static Stack<bool> _scopes;

        internal static bool InPlayerScope
        {
            get { return _scopes != null && _scopes.Count > 0 && _scopes.Peek(); }
        }

        // Runs before MinimumKillExperiencePatch so its XPMul read sees the player's multiplier.
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(Experience __instance)
        {
            if (_scopes == null)
            {
                _scopes = new Stack<bool>();
            }
            bool isPlayer = false;
            try
            {
                isPlayer = __instance != null && __instance.ParentObject != null && __instance.ParentObject.IsPlayer();
            }
            catch
            {
                isPlayer = false;
            }
            _scopes.Push(isPlayer);
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            if (_scopes != null && _scopes.Count > 0)
            {
                _scopes.Pop();
            }
            return __exception;
        }
    }

    [HarmonyPatch(typeof(XRLCore), nameof(XRLCore.XPMul), MethodType.Getter)]
    internal static class ExperienceMultiplierPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ref float __result)
        {
            try
            {
                if (!QudTweakerOptions.MasterEnabled
                    || !QudTweakerOptions.ExperienceEnabled
                    || !ExperienceMultiplierScopePatch.InPlayerScope)
                {
                    return;
                }

                double multiplier = QudTweakerOptions.ExperienceMultiplier;
                if (double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier < 0.0)
                {
                    QudTweakerLog.WarnOnce(
                        "experience.multiplier.invalid",
                        "Ignored an invalid experience multiplier; vanilla experience scaling remains active.");
                    return;
                }

                double scaled = __result * multiplier;
                if (double.IsNaN(scaled) || double.IsInfinity(scaled) || scaled > float.MaxValue)
                {
                    QudTweakerLog.WarnOnce(
                        "experience.multiplier.overflow",
                        "Ignored an experience multiplier that would overflow the game's XP multiplier.");
                    return;
                }

                __result = (float)scaled;
            }
            catch (Exception ex)
            {
                QudTweakerLog.WarnOnce(
                    "experience.multiplier.failure",
                    "Experience multiplier failed open; vanilla experience scaling remains active.",
                    ex);
            }
        }
    }

    [HarmonyPatch(typeof(Experience), nameof(Experience.HandleEvent), new Type[] { typeof(AwardXPEvent) })]
    internal static class MinimumKillExperiencePatch
    {
        [HarmonyPrefix]
        private static void Prefix(Experience __instance, AwardXPEvent E)
        {
            try
            {
                if (!QudTweakerOptions.MasterEnabled
                    || !QudTweakerOptions.ExperienceEnabled
                    || !QudTweakerOptions.MinimumKillXPEnabled
                    || E == null
                    || E.Kill == null
                    || __instance == null
                    || __instance.ParentObject == null
                    || !__instance.ParentObject.IsPlayer())
                {
                    return;
                }

                int minimum = 1;
                float effectiveMultiplier = XRLCore.Core.XPMul;

                // Experience applies XPMul after applying E.Minimum. Compensate for a
                // sub-1 multiplier so an eligible kill still awards at least one XP.
                if (effectiveMultiplier > 0f && effectiveMultiplier < 1f)
                {
                    double required = Math.Ceiling(1.0 / effectiveMultiplier);
                    if (required < int.MaxValue)
                    {
                        minimum = Math.Max(1, (int)required);
                        while (minimum < int.MaxValue && (int)(minimum * effectiveMultiplier) < 1)
                        {
                            minimum++;
                        }
                    }
                }

                if (E.Minimum < minimum)
                {
                    E.Minimum = minimum;
                }
            }
            catch (Exception ex)
            {
                QudTweakerLog.WarnOnce(
                    "experience.minimum-kill.failure",
                    "Minimum kill XP failed open; the original AwardXPEvent was left unchanged.",
                    ex);
            }
        }
    }
}
