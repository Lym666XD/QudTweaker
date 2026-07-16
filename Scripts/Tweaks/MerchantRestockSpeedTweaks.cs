using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using XRL.World.Parts;

namespace QudTweaker
{
    [HarmonyPatch(
        typeof(GenericInventoryRestocker),
        nameof(GenericInventoryRestocker.TurnTick),
        new Type[] { typeof(long), typeof(int) })]
    internal static class MerchantRestockSpeedPatch
    {
        private static readonly FieldInfo RestockFrequencyField = AccessTools.Field(
            typeof(GenericInventoryRestocker),
            nameof(GenericInventoryRestocker.RestockFrequency));

        private static readonly MethodInfo EffectiveFrequencyHelper = AccessTools.Method(
            typeof(MerchantRestockSpeedPatch),
            nameof(GetEffectiveRestockFrequency));

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> source = new List<CodeInstruction>(instructions);
            List<int> frequencyLoads = FindFrequencyLoads(source);

            if (RestockFrequencyField == null
                || EffectiveFrequencyHelper == null
                || frequencyLoads.Count != 2
                || !HasExpectedComparisonRead(source, frequencyLoads[0])
                || !HasExpectedDivisionRead(source, frequencyLoads[1]))
            {
                QudTweakerLog.WarnOnce(
                    "merchant.restock-speed-transpiler-signature",
                    "Merchant restock speed was not applied because GenericInventoryRestocker.TurnTick did not match the required two RestockFrequency-read IL shapes."
                        + " Field loads=" + frequencyLoads.Count
                        + ", first=" + DescribeWindow(source, GetIndex(frequencyLoads, 0))
                        + ", second=" + DescribeWindow(source, GetIndex(frequencyLoads, 1)) + ".");
                return source;
            }

            List<CodeInstruction> output = new List<CodeInstruction>(source.Count + 2);
            for (int i = 0; i < source.Count; i++)
            {
                output.Add(source[i]);
                if (i == frequencyLoads[0] || i == frequencyLoads[1])
                {
                    output.Add(new CodeInstruction(OpCodes.Call, EffectiveFrequencyHelper));
                }
            }
            return output;
        }

        private static List<int> FindFrequencyLoads(List<CodeInstruction> instructions)
        {
            List<int> matches = new List<int>(2);
            if (RestockFrequencyField == null)
            {
                return matches;
            }

            for (int i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].opcode == OpCodes.Ldfld
                    && Equals(instructions[i].operand, RestockFrequencyField))
                {
                    matches.Add(i);
                }
            }
            return matches;
        }

        private static bool HasExpectedComparisonRead(
            List<CodeInstruction> instructions,
            int index)
        {
            if (index < 2 || index + 1 >= instructions.Count)
            {
                return false;
            }

            OpCode comparison = instructions[index + 1].opcode;
            return instructions[index - 1].opcode == OpCodes.Ldarg_0
                && IsLoadLocal(instructions[index - 2].opcode)
                && (comparison == OpCodes.Blt
                    || comparison == OpCodes.Blt_S
                    || comparison == OpCodes.Bge
                    || comparison == OpCodes.Bge_S)
                && !HasLabels(instructions[index + 1]);
        }

        private static bool HasExpectedDivisionRead(
            List<CodeInstruction> instructions,
            int index)
        {
            return index >= 2
                && index + 1 < instructions.Count
                && instructions[index - 1].opcode == OpCodes.Ldarg_0
                && IsLoadLocal(instructions[index - 2].opcode)
                && instructions[index + 1].opcode == OpCodes.Div
                && !HasLabels(instructions[index + 1]);
        }

        private static bool IsLoadLocal(OpCode opcode)
        {
            return opcode == OpCodes.Ldloc
                || opcode == OpCodes.Ldloc_S
                || opcode == OpCodes.Ldloc_0
                || opcode == OpCodes.Ldloc_1
                || opcode == OpCodes.Ldloc_2
                || opcode == OpCodes.Ldloc_3;
        }

        private static bool HasLabels(CodeInstruction instruction)
        {
            return instruction.labels != null && instruction.labels.Count > 0;
        }

        private static int GetIndex(List<int> indexes, int position)
        {
            return position >= 0 && position < indexes.Count ? indexes[position] : -1;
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
            int first = Math.Max(0, center - 3);
            int last = Math.Min(instructions.Count - 1, center + 2);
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

        private static long GetEffectiveRestockFrequency(long originalFrequency)
        {
            try
            {
                if (originalFrequency <= 0L
                    || !QudTweakerFeatureGate.CanRun(true))
                {
                    return originalFrequency;
                }

                int multiplier = Math.Max(
                    1,
                    Math.Min(10, QudTweakerOptions.MerchantRestockSpeedMultiplier));
                if (multiplier <= 1)
                {
                    return originalFrequency;
                }

                // Overflow-safe integer ceiling division. The result remains at
                // least one tick and the serialized source field is never changed.
                long effectiveFrequency = originalFrequency / multiplier;
                if (originalFrequency % multiplier != 0L)
                {
                    effectiveFrequency++;
                }
                return Math.Max(1L, effectiveFrequency);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "merchant.restock-speed-runtime",
                    "Merchant restock speed failed open; TurnTick will use the merchant's original RestockFrequency.",
                    exception);
                return originalFrequency;
            }
        }
    }
}
