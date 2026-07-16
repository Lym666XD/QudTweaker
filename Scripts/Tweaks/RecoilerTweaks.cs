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
        typeof(ITeleporter),
        nameof(ITeleporter.AttemptTeleport),
        new Type[] { typeof(GameObject), typeof(IEvent) })]
    internal static class RecoilerCombatPatch
    {
        private static readonly FieldInfo UsableInCombatField = AccessTools.Field(
            typeof(ITeleporter),
            nameof(ITeleporter.UsableInCombat));

        private static readonly MethodInfo AreHostilesNearbyMethod = AccessTools.Method(
            typeof(GameObject),
            nameof(GameObject.AreHostilesNearby),
            new Type[0]);

        private static readonly MethodInfo HostileCheckHelper = AccessTools.Method(
            typeof(RecoilerCombatPatch),
            nameof(AreHostilesNearby));

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> source = new List<CodeInstruction>(instructions);
            int hostileCallIndex = FindUniqueHostileCall(source);
            if (!HasExpectedHostileGuard(source, hostileCallIndex))
            {
                QudTweakerLog.WarnOnce(
                    "recoiler-combat-transpiler-signature",
                    "Recoiler-in-combat patch was not applied because the current ITeleporter.AttemptTeleport hostile guard did not match the required unique IL shape."
                        + " Hostile calls=" + CountHostileCalls(source)
                        + ", combat field loads=" + CountCombatFieldLoads(source)
                        + ", call index=" + hostileCallIndex
                        + ", window=" + DescribeWindow(source, hostileCallIndex) + ".");
                return source;
            }

            List<CodeInstruction> output = new List<CodeInstruction>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                CodeInstruction instruction = source[i];
                if (i == hostileCallIndex)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = HostileCheckHelper;
                }
                output.Add(instruction);
            }
            return output;
        }

        private static int FindUniqueHostileCall(List<CodeInstruction> instructions)
        {
            int index = -1;
            for (int i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].Calls(AreHostilesNearbyMethod))
                {
                    if (index >= 0)
                    {
                        return -1;
                    }
                    index = i;
                }
            }
            return index;
        }

        private static int CountHostileCalls(List<CodeInstruction> instructions)
        {
            int count = 0;
            for (int i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].Calls(AreHostilesNearbyMethod))
                {
                    count++;
                }
            }
            return count;
        }

        private static bool HasExpectedHostileGuard(List<CodeInstruction> instructions, int hostileCallIndex)
        {
            if (hostileCallIndex < 4
                || hostileCallIndex + 1 >= instructions.Count
                || UsableInCombatField == null
                || AreHostilesNearbyMethod == null
                || HostileCheckHelper == null
                || CountCombatFieldLoads(instructions) != 1)
            {
                return false;
            }

            CodeInstruction combatBranch = instructions[hostileCallIndex - 2];
            CodeInstruction hostileBranch = instructions[hostileCallIndex + 1];
            int combatTarget = FindBranchTarget(instructions, combatBranch);
            int hostileTarget = FindBranchTarget(instructions, hostileBranch);
            return instructions[hostileCallIndex - 4].opcode == OpCodes.Ldarg_0
                && instructions[hostileCallIndex - 3].opcode == OpCodes.Ldfld
                && Equals(instructions[hostileCallIndex - 3].operand, UsableInCombatField)
                && (combatBranch.opcode == OpCodes.Brtrue || combatBranch.opcode == OpCodes.Brtrue_S)
                && instructions[hostileCallIndex - 1].opcode == OpCodes.Ldarg_1
                && (hostileBranch.opcode == OpCodes.Brfalse || hostileBranch.opcode == OpCodes.Brfalse_S)
                && combatTarget >= 0
                && combatTarget == hostileTarget;
        }

        private static int FindBranchTarget(List<CodeInstruction> instructions, CodeInstruction branch)
        {
            if (!(branch.operand is Label target))
            {
                return -1;
            }
            for (int i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].labels != null && instructions[i].labels.Contains(target))
                {
                    return i;
                }
            }
            return -1;
        }

        private static int CountCombatFieldLoads(List<CodeInstruction> instructions)
        {
            int count = 0;
            for (int i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].opcode == OpCodes.Ldfld
                    && Equals(instructions[i].operand, UsableInCombatField))
                {
                    count++;
                }
            }
            return count;
        }

        private static string DescribeWindow(List<CodeInstruction> instructions, int center)
        {
            if (center < 0 || center >= instructions.Count)
            {
                return "unavailable";
            }
            StringBuilder text = new StringBuilder();
            int first = Math.Max(0, center - 5);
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

        private static bool AreHostilesNearby(GameObject actor)
        {
            try
            {
                if (QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.RecoilWithHostilesEnabled, actor))
                {
                    return false;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "recoiler-combat-runtime",
                    "Recoiler-in-combat option check failed; the original nearby-hostiles restriction was retained.",
                    exception);
            }
            return actor.AreHostilesNearby();
        }
    }
}
