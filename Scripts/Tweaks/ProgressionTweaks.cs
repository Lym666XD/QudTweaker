using System;
using System.Reflection;
using HarmonyLib;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    /// <summary>
    /// Locates the level-up and lost-chance hooks in whichever game build is running.
    /// Up to 2.0.211 GetLevelUpPointsEvent.GetFor returns the final level-up amounts
    /// through ref parameters. From 2.0.213 (the Diaspora branch) Leveler.LevelUp
    /// fills a pooled GetLevelUpPointsEvent, lets parts adjust it, then applies each
    /// entry with the static Leveler.AddStatValue. Every member is looked up by name
    /// so this file compiles against both builds; patches whose hook is absent are
    /// skipped by Prepare.
    /// </summary>
    internal static class ProgressionApi
    {
        // compat-optional: up to 2.0.211
        internal static readonly MethodInfo LegacyLevelUpPointsGetFor = AccessTools.Method(
            typeof(GetLevelUpPointsEvent),
            "GetFor",
            new Type[]
            {
                typeof(GameObject), typeof(int),
                typeof(int).MakeByRefType(), typeof(int).MakeByRefType(), typeof(int).MakeByRefType(),
                typeof(int).MakeByRefType(), typeof(int).MakeByRefType(), typeof(int).MakeByRefType()
            });

        // compat-optional: 2.0.213 and later
        internal static readonly MethodInfo ModernLevelUp = LegacyLevelUpPointsGetFor == null
            ? FindMethod(typeof(Leveler), "LevelUp", false, typeof(GameObject), typeof(GameObject), typeof(string), typeof(IEvent))
            : null;

        // compat-optional: 2.0.213 and later. The fourth parameter is the level-up
        // message builder; it is not needed here.
        internal static readonly MethodInfo ModernAddStatValue = LegacyLevelUpPointsGetFor == null
            ? FindMethod(typeof(Leveler), "AddStatValue", true, typeof(GameObject), typeof(string), typeof(int), null)
            : null;

        // compat-optional: 2.0.213 and later
        internal static readonly MethodInfo ModernModSP = LegacyLevelUpPointsGetFor == null
            ? FindMethod(typeof(Leveler), "ModSP", false, typeof(GetLevelUpPointsEvent))
            : null;

        // compat-optional: 2.0.213 and later
        internal static readonly PropertyInfo ModernMutationPoints = LegacyLevelUpPointsGetFor == null
            ? AccessTools.Property(typeof(GetLevelUpPointsEvent), "MutationPoints")
            : null;

        internal static bool HasModernLevelUp
        {
            get { return ModernLevelUp != null && ModernAddStatValue != null; }
        }

        // compat-optional. 2.0.213: GetFor(Actor, BaseLostChance, ref PercentageBonus, TravelClass, DefaultLimit,
        // OverrideDefaultLimit) returns the final chance of getting lost, and the other
        // overloads forward to it.
        internal static readonly MethodInfo ModernLostChanceGetFor = AccessTools.Method(
            typeof(GetLostChanceEvent),
            "GetFor",
            new Type[]
            {
                typeof(GameObject), typeof(int), typeof(int).MakeByRefType(),
                typeof(string), typeof(int), typeof(bool)
            });

        // compat-optional. Up to 2.0.211: the only GetFor(Actor, TravelClass, PercentageBonus, DefaultLimit,
        // OverrideDefaultLimit) returns the percentage reduction of the base chance.
        internal static readonly MethodInfo LegacyLostChanceGetFor = ModernLostChanceGetFor == null
            ? AccessTools.Method(
                typeof(GetLostChanceEvent),
                "GetFor",
                new Type[] { typeof(GameObject), typeof(string), typeof(int), typeof(int), typeof(bool) })
            : null;

        private static MethodInfo FindMethod(Type type, string name, bool isStatic, params Type[] parameterTypes)
        {
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
            {
                if (method.Name != name || method.IsStatic != isStatic)
                {
                    continue;
                }
                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length != parameterTypes.Length)
                {
                    continue;
                }
                bool matches = true;
                for (int i = 0; i < parameters.Length && matches; i++)
                {
                    matches = parameterTypes[i] == null || parameters[i].ParameterType == parameterTypes[i];
                }
                if (matches)
                {
                    return method;
                }
            }
            return null;
        }
    }

    internal static class LevelUpPointsScaling
    {
        internal static bool TryGetMultiplier(GameObject actor, out double multiplier)
        {
            multiplier = 1.0;
            if (!QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.LevelUpPointsEnabled, actor))
            {
                return false;
            }
            multiplier = QudTweakerOptions.LevelUpPointsMultiplier;
            return !double.IsNaN(multiplier) && !double.IsInfinity(multiplier) && multiplier > 1.0;
        }

        internal static int Scale(int value, double multiplier)
        {
            if (value <= 0)
            {
                return value;
            }
            double scaled = Math.Floor(value * multiplier + 0.5);
            return scaled >= int.MaxValue ? int.MaxValue : (int)scaled;
        }

        internal static void WarnFailedOpen(Exception exception)
        {
            QudTweakerLog.WarnOnce(
                "level-up-points",
                "Level-up points multiplier failed open; the original level-up amounts were kept.",
                exception);
        }
    }

    /// <summary>
    /// Scales the points the player character gains at each level-up (up to 2.0.211).
    /// Leveler.LevelUp asks GetLevelUpPointsEvent.GetFor for the final amounts after
    /// every part has adjusted them, so a postfix sees the same numbers the level-up
    /// applies. Companions level through the same path and are left unchanged.
    /// </summary>
    [HarmonyPatch]
    internal static class LevelUpPointsMultiplierPatch
    {
        private static bool Prepare()
        {
            return ProgressionApi.LegacyLevelUpPointsGetFor != null;
        }

        private static MethodBase TargetMethod()
        {
            return ProgressionApi.LegacyLevelUpPointsGetFor;
        }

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
                double multiplier;
                if (!LevelUpPointsScaling.TryGetMultiplier(Actor, out multiplier))
                {
                    return;
                }

                HitPoints = LevelUpPointsScaling.Scale(HitPoints, multiplier);
                SkillPoints = LevelUpPointsScaling.Scale(SkillPoints, multiplier);
                MutationPoints = LevelUpPointsScaling.Scale(MutationPoints, multiplier);
                AttributePoints = LevelUpPointsScaling.Scale(AttributePoints, multiplier);
            }
            catch (Exception exception)
            {
                LevelUpPointsScaling.WarnFailedOpen(exception);
            }
        }
    }

    /// <summary>
    /// Marks which creature is inside Leveler.LevelUp (2.0.213 and later), so the
    /// AddStatValue prefix below scales level-up amounts only. Character creation
    /// applies its starting progression through the same AddStatValue.
    /// </summary>
    [HarmonyPatch]
    internal static class ModernLevelUpScopePatch
    {
        internal static GameObject LevelingActor;

        private static bool Prepare()
        {
            return ProgressionApi.HasModernLevelUp;
        }

        private static MethodBase TargetMethod()
        {
            return ProgressionApi.ModernLevelUp;
        }

        [HarmonyPrefix]
        private static void Prefix(Leveler __instance, out GameObject __state)
        {
            __state = LevelingActor;
            try
            {
                LevelingActor = __instance?.ParentObject;
            }
            catch
            {
                LevelingActor = null;
            }
        }

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception, GameObject __state)
        {
            LevelingActor = __state;
            return __exception;
        }
    }

    /// <summary>
    /// Scales the player's level-up hit points, skill points, mutation points and
    /// attribute points (2.0.213 and later). LevelUp applies the event's final amounts
    /// one stat at a time through this method, after every part has adjusted them.
    /// </summary>
    [HarmonyPatch]
    internal static class ModernLevelUpPointsMultiplierPatch
    {
        private static bool Prepare()
        {
            return ProgressionApi.HasModernLevelUp;
        }

        private static MethodBase TargetMethod()
        {
            return ProgressionApi.ModernAddStatValue;
        }

        [HarmonyPrefix]
        private static void Prefix(GameObject Object, string Name, ref int Value)
        {
            try
            {
                if (Object == null
                    || !ReferenceEquals(Object, ModernLevelUpScopePatch.LevelingActor)
                    || (Name != "Hitpoints" && Name != "SP" && Name != "MP" && Name != "AP"))
                {
                    return;
                }

                double multiplier;
                if (LevelUpPointsScaling.TryGetMultiplier(Object, out multiplier))
                {
                    Value = LevelUpPointsScaling.Scale(Value, multiplier);
                }
            }
            catch (Exception exception)
            {
                LevelUpPointsScaling.WarnFailedOpen(exception);
            }
        }
    }

    /// <summary>
    /// Up to 2.0.211, GetLostChanceEvent returns the percentage by which the base
    /// chance of getting lost on the world map is reduced (vanilla caps it at 95).
    /// TerrainTravel computes LostChance * (100 - reduction) / 100, so a full 100%
    /// reduction means the player never gets lost. Overland encounters are a
    /// separate system and are unaffected.
    /// </summary>
    [HarmonyPatch]
    internal static class NeverGetLostPatch
    {
        private static bool Prepare()
        {
            return ProgressionApi.LegacyLostChanceGetFor != null;
        }

        private static MethodBase TargetMethod()
        {
            return ProgressionApi.LegacyLostChanceGetFor;
        }

        [HarmonyPostfix]
        private static void Postfix(GameObject Actor, ref int __result)
        {
            NeverGetLost.Apply(Actor, ref __result, 100);
        }
    }

    /// <summary>
    /// From 2.0.213, GetLostChanceEvent.GetFor returns the final chance of getting
    /// lost, which TerrainTravel rolls against directly; zero means never lost.
    /// </summary>
    [HarmonyPatch]
    internal static class ModernNeverGetLostPatch
    {
        private static bool Prepare()
        {
            return ProgressionApi.ModernLostChanceGetFor != null;
        }

        private static MethodBase TargetMethod()
        {
            return ProgressionApi.ModernLostChanceGetFor;
        }

        [HarmonyPostfix]
        private static void Postfix(GameObject Actor, ref int __result)
        {
            NeverGetLost.Apply(Actor, ref __result, 0);
        }
    }

    internal static class NeverGetLost
    {
        internal static void Apply(GameObject actor, ref int result, int neverLostValue)
        {
            try
            {
                if (QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.NeverGetLostEnabled, actor))
                {
                    result = neverLostValue;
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
