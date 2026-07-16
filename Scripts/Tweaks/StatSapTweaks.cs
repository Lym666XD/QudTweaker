using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    [HarmonyPatch(
        typeof(SapOnPenetration),
        nameof(SapOnPenetration.FireEvent),
        new Type[] { typeof(Event) })]
    internal static class PreventPermanentStatSapPatch
    {
        private static readonly MethodInfo GetStatMethod = AccessTools.Method(
            typeof(GameObject),
            nameof(GameObject.GetStat),
            new Type[] { typeof(string) });

        private static readonly FieldInfo SapStatField = AccessTools.Field(
            typeof(SapOnPenetration),
            nameof(SapOnPenetration.Stat));

        private static readonly MethodInfo BaseValueGetter = AccessTools.PropertyGetter(
            typeof(Statistic),
            nameof(Statistic.BaseValue));

        private static readonly MethodInfo BaseValueSetter = AccessTools.PropertySetter(
            typeof(Statistic),
            nameof(Statistic.BaseValue));

        private static readonly MethodInfo SetBaseValueHelper = AccessTools.Method(
            typeof(PreventPermanentStatSapPatch),
            nameof(SetBaseValue));

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> source = new List<CodeInstruction>(instructions);
            int getStatCalls = CountCalls(source, GetStatMethod);
            int getterCalls = CountCalls(source, BaseValueGetter);
            int setterCalls = CountCalls(source, BaseValueSetter);
            int setterIndex = FindUniqueCall(source, BaseValueSetter);

            if (!HasExpectedPermanentDrainShape(source, setterIndex)
                || SetBaseValueHelper == null)
            {
                QudTweakerLog.WarnOnce(
                    "stat-sap-transpiler-signature",
                    "Permanent Stat Sap protection was not applied because SapOnPenetration.FireEvent did not match the required unique BaseValue-decrement IL shape."
                        + " Matches: GetStat=" + getStatCalls
                        + ", BaseValue.get=" + getterCalls
                        + ", BaseValue.set=" + setterCalls
                        + ", setterIndex=" + setterIndex
                        + ", window=" + DescribeWindow(source, setterIndex) + ".");
                return source;
            }

            CodeInstruction setter = source[setterIndex];
            setter.opcode = OpCodes.Call;
            setter.operand = SetBaseValueHelper;
            return source;
        }

        private static bool HasExpectedPermanentDrainShape(
            List<CodeInstruction> instructions,
            int setterIndex)
        {
            if (setterIndex < 6
                || GetStatMethod == null
                || SapStatField == null
                || BaseValueGetter == null
                || BaseValueSetter == null
                || CountCalls(instructions, GetStatMethod) != 1
                || CountCalls(instructions, BaseValueGetter) != 1
                || CountCalls(instructions, BaseValueSetter) != 1)
            {
                return false;
            }

            int getterIndex = setterIndex - 3;
            return instructions[setterIndex - 1].opcode == OpCodes.Sub
                && instructions[getterIndex].Calls(BaseValueGetter)
                && instructions[getterIndex - 1].opcode == OpCodes.Dup
                && instructions[getterIndex - 2].Calls(GetStatMethod)
                && instructions[getterIndex - 3].opcode == OpCodes.Ldfld
                && Equals(instructions[getterIndex - 3].operand, SapStatField);
        }

        private static int CountCalls(
            List<CodeInstruction> instructions,
            MethodInfo method)
        {
            if (method == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].Calls(method))
                {
                    count++;
                }
            }
            return count;
        }

        private static int FindUniqueCall(
            List<CodeInstruction> instructions,
            MethodInfo method)
        {
            if (method == null)
            {
                return -1;
            }

            int index = -1;
            for (int i = 0; i < instructions.Count; i++)
            {
                if (!instructions[i].Calls(method))
                {
                    continue;
                }
                if (index >= 0)
                {
                    return -1;
                }
                index = i;
            }
            return index;
        }

        private static string DescribeWindow(
            List<CodeInstruction> instructions,
            int center)
        {
            if (center < 0 || center >= instructions.Count)
            {
                return "unavailable";
            }

            StringBuilder text = new StringBuilder();
            int first = Math.Max(0, center - 7);
            int last = Math.Min(instructions.Count - 1, center + 1);
            for (int i = first; i <= last; i++)
            {
                if (text.Length > 0)
                {
                    text.Append(" | ");
                }
                text.Append(i).Append(':').Append(instructions[i].opcode);
                if (instructions[i].operand != null)
                {
                    text.Append(' ').Append(instructions[i].operand);
                }
            }
            return text.ToString();
        }

        private static void SetBaseValue(Statistic statistic, int value)
        {
            try
            {
                if (ShouldPreventPermanentDrain(statistic, value))
                {
                    return;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "stat-sap-runtime",
                    "Permanent Stat Sap protection failed open; the original BaseValue change will be applied.",
                    exception);
            }

            statistic.BaseValue = value;
        }

        private static bool ShouldPreventPermanentDrain(Statistic statistic, int value)
        {
            if (statistic == null
                || value >= statistic.BaseValue
                || !QudTweakerFeatureGate.CanRun(QudTweakerOptions.PreventPermanentStatSapEnabled))
            {
                return false;
            }

            GameObject owner = statistic.Owner;
            return owner?.IsOriginalPlayerBody() == true
                && IsProtectedPrimaryAttribute(statistic.Name);
        }

        private static bool IsProtectedPrimaryAttribute(string stat)
        {
            return string.Equals(stat, "Strength", StringComparison.Ordinal)
                || string.Equals(stat, "Toughness", StringComparison.Ordinal)
                || string.Equals(stat, "Agility", StringComparison.Ordinal)
                || string.Equals(stat, "Intelligence", StringComparison.Ordinal)
                || string.Equals(stat, "Ego", StringComparison.Ordinal)
                || string.Equals(stat, "Willpower", StringComparison.Ordinal);
        }
    }
}
