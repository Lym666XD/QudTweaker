using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Qud.API;
using XRL.Rules;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudTweaker
{
    [HarmonyPatch(
        typeof(Garbage),
        nameof(Garbage.AttemptRifle),
        new Type[] { typeof(GameObject), typeof(bool), typeof(Cell), typeof(List<GameObject>) })]
    internal static class GarbageAttemptRiflePatch
    {
        private static readonly MethodInfo In100Method = AccessTools.Method(
            typeof(Extensions),
            nameof(Extensions.in100),
            new Type[] { typeof(int) });

        private static readonly MethodInfo StatRandomMethod = AccessTools.Method(
            typeof(Stat),
            nameof(Stat.Random),
            new Type[] { typeof(int), typeof(int) });

        private static readonly MethodInfo TierConstrainMethod = AccessTools.Method(
            typeof(Tier),
            nameof(Tier.Constrain),
            new Type[] { typeof(int) });

        private static readonly MethodInfo StringConcatMethod = AccessTools.Method(
            typeof(string),
            nameof(string.Concat),
            new Type[] { typeof(string), typeof(string) });

        private static readonly MethodInfo RandomNoteMethod = AccessTools.Method(
            typeof(JournalAPI),
            nameof(JournalAPI.GetRandomUnrevealedNote),
            new Type[] { typeof(Predicate<IBaseJournalEntry>) });

        private static readonly MethodInfo JournalRollHelper = AccessTools.Method(
            typeof(GarbageAttemptRiflePatch),
            nameof(RollJournal));

        private static readonly MethodInfo ClassificationHelper = AccessTools.Method(
            typeof(GarbageAttemptRiflePatch),
            nameof(RollClassification));

        private static readonly MethodInfo ScrapPopulationHelper = AccessTools.Method(
            typeof(GarbageAttemptRiflePatch),
            nameof(AdjustScrapPopulation));

        private static readonly MethodInfo NoteHelper = AccessTools.Method(
            typeof(GarbageAttemptRiflePatch),
            nameof(ChooseJournalNote));

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> source = new List<CodeInstruction>(instructions);
            int journalRolls = CountCalls(source, In100Method);
            int classifications = CountCalls(source, StatRandomMethod);
            int tiers = CountCalls(source, TierConstrainMethod);
            int notes = CountCalls(source, RandomNoteMethod);
            int scrapTables = CountScrapPopulationConcats(source);
            bool classificationShape = HasOriginalClassificationShape(source);

            if (journalRolls != 1 || classifications != 1 || tiers != 1 || notes != 1 || scrapTables != 1 || !classificationShape)
            {
                QudTweakerLog.WarnOnce(
                    "garbage-transpiler-signature",
                    "Garbage probability patch was not applied because the current AttemptRifle IL did not match the required unique anchors and original classification branch shape."
                        + " Matches: journal=" + journalRolls
                        + ", classification=" + classifications
                        + ", tier=" + tiers
                        + ", note=" + notes
                        + ", scrapTable=" + scrapTables
                        + ", originalClassificationShape=" + classificationShape + ".");
                return source;
            }

            List<CodeInstruction> output = new List<CodeInstruction>(source.Count + 4);
            for (int i = 0; i < source.Count; i++)
            {
                CodeInstruction instruction = source[i];
                if (instruction.Calls(In100Method))
                {
                    AppendActorAndReplace(output, instruction, JournalRollHelper);
                }
                else if (instruction.Calls(StatRandomMethod))
                {
                    AppendActorAndReplace(output, instruction, ClassificationHelper);
                }
                else if (instruction.Calls(RandomNoteMethod))
                {
                    AppendActorAndReplace(output, instruction, NoteHelper);
                }
                else if (IsScrapPopulationConcat(source, i))
                {
                    output.Add(instruction);
                    output.Add(new CodeInstruction(OpCodes.Ldarg_1));
                    output.Add(new CodeInstruction(OpCodes.Call, ScrapPopulationHelper));
                }
                else
                {
                    output.Add(instruction);
                }
            }
            return output;
        }

        private static void AppendActorAndReplace(
            List<CodeInstruction> output,
            CodeInstruction originalCall,
            MethodInfo replacement)
        {
            CodeInstruction loadActor = new CodeInstruction(OpCodes.Ldarg_1);
            if (originalCall.labels != null && originalCall.labels.Count > 0)
            {
                loadActor.labels.AddRange(originalCall.labels);
                originalCall.labels.Clear();
            }
            output.Add(loadActor);
            originalCall.operand = replacement;
            output.Add(originalCall);
        }

        private static int CountCalls(List<CodeInstruction> instructions, MethodInfo method)
        {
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

        private static int CountScrapPopulationConcats(List<CodeInstruction> instructions)
        {
            int count = 0;
            for (int i = 0; i < instructions.Count; i++)
            {
                if (IsScrapPopulationConcat(instructions, i))
                {
                    count++;
                }
            }
            return count;
        }

        private static bool HasOriginalClassificationShape(List<CodeInstruction> instructions)
        {
            int randomIndex = -1;
            int scrapConcatIndex = -1;
            for (int i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].Calls(StatRandomMethod))
                {
                    randomIndex = i;
                }
                if (scrapConcatIndex < 0 && IsScrapPopulationConcat(instructions, i))
                {
                    scrapConcatIndex = i;
                }
            }
            if (randomIndex < 2
                || scrapConcatIndex <= randomIndex
                || !LoadsInt32(instructions[randomIndex - 2], 1)
                || !LoadsInt32(instructions[randomIndex - 1], 100))
            {
                return false;
            }

            int threshold75 = -1;
            int threshold99 = -1;
            for (int i = randomIndex + 1; i < scrapConcatIndex; i++)
            {
                if (LoadsInt32(instructions[i], 75))
                {
                    if (threshold75 >= 0)
                    {
                        return false;
                    }
                    threshold75 = i;
                }
                else if (LoadsInt32(instructions[i], 99))
                {
                    if (threshold99 >= 0)
                    {
                        return false;
                    }
                    threshold99 = i;
                }
            }

            return threshold75 >= 0
                && threshold99 > threshold75
                && threshold75 + 1 < instructions.Count
                && threshold99 + 1 < instructions.Count
                && (instructions[threshold75 + 1].opcode == OpCodes.Ble
                    || instructions[threshold75 + 1].opcode == OpCodes.Ble_S)
                && (instructions[threshold99 + 1].opcode == OpCodes.Bgt
                    || instructions[threshold99 + 1].opcode == OpCodes.Bgt_S);
        }

        private static bool LoadsInt32(CodeInstruction instruction, int value)
        {
            if (instruction.opcode == OpCodes.Ldc_I4)
            {
                return instruction.operand is int operand && operand == value;
            }
            if (instruction.opcode == OpCodes.Ldc_I4_S)
            {
                if (instruction.operand is sbyte signed)
                {
                    return signed == value;
                }
                if (instruction.operand is byte unsigned)
                {
                    return unsigned == value;
                }
                return instruction.operand is int shortInt && shortInt == value;
            }
            switch (value)
            {
                case -1: return instruction.opcode == OpCodes.Ldc_I4_M1;
                case 0: return instruction.opcode == OpCodes.Ldc_I4_0;
                case 1: return instruction.opcode == OpCodes.Ldc_I4_1;
                case 2: return instruction.opcode == OpCodes.Ldc_I4_2;
                case 3: return instruction.opcode == OpCodes.Ldc_I4_3;
                case 4: return instruction.opcode == OpCodes.Ldc_I4_4;
                case 5: return instruction.opcode == OpCodes.Ldc_I4_5;
                case 6: return instruction.opcode == OpCodes.Ldc_I4_6;
                case 7: return instruction.opcode == OpCodes.Ldc_I4_7;
                case 8: return instruction.opcode == OpCodes.Ldc_I4_8;
                default: return false;
            }
        }

        private static bool IsScrapPopulationConcat(List<CodeInstruction> instructions, int index)
        {
            return index >= 3
                && instructions[index].Calls(StringConcatMethod)
                && instructions[index - 3].opcode == OpCodes.Ldstr
                && string.Equals(instructions[index - 3].operand as string, "Scrap ", StringComparison.Ordinal);
        }

        private static bool RollJournal(int originalEffectiveChance, GameObject actor)
        {
            if (!QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.GarbageEnabled, actor))
            {
                if (originalEffectiveChance <= 0)
                {
                    return false;
                }
                return originalEffectiveChance >= 100 || Stat.Random(1, 100) <= originalEffectiveChance;
            }

            int threshold = ProbabilityToTenThousandths(QudTweakerOptions.JournalChance);
            bool rolled = threshold >= 10000 || (threshold > 0 && Stat.Random(1, 10000) <= threshold);
            return rolled && JournalAPI.GetUnrevealedNotes().Count > 0;
        }

        private static int RollClassification(int minimum, int maximum, GameObject actor)
        {
            if (!QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.GarbageEnabled, actor))
            {
                return Stat.Random(minimum, maximum);
            }

            QudTweakerGarbageProbabilities probabilities = QudTweakerOptions.GarbageProbabilities;
            int scrapThreshold = ProbabilityToTenThousandths(probabilities.Scrap);
            int itemThreshold = ProbabilityToTenThousandths(probabilities.Scrap + probabilities.Junk);
            int roll = Stat.Random(1, 10000);
            if (roll <= scrapThreshold)
            {
                return 76;
            }
            if (roll <= itemThreshold)
            {
                return 100;
            }
            return 1;
        }

        private static string AdjustScrapPopulation(string population, GameObject actor)
        {
            if (!QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.GarbageEnabled, actor)
                || string.IsNullOrEmpty(population)
                || !population.StartsWith("Scrap ", StringComparison.Ordinal))
            {
                return population;
            }

            int tier;
            if (!int.TryParse(population.Substring(6), NumberStyles.Integer, CultureInfo.InvariantCulture, out tier))
            {
                return population;
            }
            return "Scrap " + Tier.Constrain(tier + 1).ToString(CultureInfo.InvariantCulture);
        }

        private static IBaseJournalEntry ChooseJournalNote(
            Predicate<IBaseJournalEntry> originalFilter,
            GameObject actor)
        {
            if (QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.GarbageEnabled, actor)
                && QudTweakerConfig.PreferUsefulJournals)
            {
                IBaseJournalEntry preferred = JournalAPI.GetRandomUnrevealedNote(
                    entry => entry is JournalMapNote && (originalFilter == null || originalFilter(entry)));
                if (preferred != null)
                {
                    return preferred;
                }
            }
            return JournalAPI.GetRandomUnrevealedNote(originalFilter);
        }

        private static int ProbabilityToTenThousandths(double probability)
        {
            if (double.IsNaN(probability) || probability <= 0.0)
            {
                return 0;
            }
            if (probability >= 1.0)
            {
                return 10000;
            }
            return (int)Math.Round(probability * 10000.0, MidpointRounding.AwayFromZero);
        }
    }
}
