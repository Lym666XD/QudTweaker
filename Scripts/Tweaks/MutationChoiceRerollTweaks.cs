using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using HistoryKit;
using Qud.API;
using XRL;
using XRL.Language;
using XRL.UI;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;

namespace QudTweaker
{
    /// <summary>
    /// Replaces only the player's ordinary mutation-choice window while enabled.
    /// Candidate generation and mutation application intentionally mirror the
    /// original StatusScreen.BuyRandomMutation flow; the only new action is an
    /// unlimited, cost-free reroll before a mutation is selected.
    /// </summary>
    /// <remarks>
    /// Only the 2.0.211 BuyRandomMutation(GameObject) flow is mirrored. The 2.0.213
    /// (Diaspora) build replaced it with BuyRandomMutation(GameObject, bool) and new
    /// mutation entries, so on that build this patch is skipped and the game's own
    /// window is used.
    /// </remarks>
    [HarmonyPatch]
    internal static class MutationChoiceRerollPatch
    {
        private const string SeedChannel = "RandomMutationBuy";

        // compat-optional: (GameObject) overload exists up to 2.0.211
        private static readonly MethodInfo TargetBuyRandomMutation = AccessTools.Method(
            typeof(StatusScreen),
            "BuyRandomMutation",
            new Type[] { typeof(GameObject) });

        // compat-optional: MutationEntry.Mutation (the entry's display instance) is absent from 2.0.213.
        private static readonly PropertyInfo EntryMutationProperty = AccessTools.Property(
            typeof(MutationEntry),
            "Mutation");

        private static bool _reportedUnavailable;

        private static bool Prepare()
        {
            if (TargetBuyRandomMutation != null && EntryMutationProperty != null)
            {
                return true;
            }
            if (!_reportedUnavailable)
            {
                _reportedUnavailable = true;
                QudTweakerLog.Info("Mutation-choice reroll is unavailable on this game build; the game's own mutation window is used.");
            }
            return false;
        }

        private static MethodBase TargetMethod()
        {
            return TargetBuyRandomMutation;
        }

        private static readonly MethodInfo GetMutatePoolMethod = AccessTools.Method(
            typeof(Mutations),
            nameof(Mutations.GetMutatePool),
            new Type[] { typeof(Predicate<MutationEntry>), typeof(bool) });

        private static readonly MethodInfo SelectionCountMethod = AccessTools.Method(
            typeof(GetRandomBuyMutationCountEvent),
            nameof(GetRandomBuyMutationCountEvent.GetFor),
            new Type[] { typeof(GameObject), typeof(int) });

        private static readonly MethodInfo ChimeraRollCountMethod = AccessTools.Method(
            typeof(GetRandomBuyChimericBodyPartRollsEvent),
            nameof(GetRandomBuyChimericBodyPartRollsEvent.GetFor),
            new Type[] { typeof(GameObject), typeof(int) });

        private static readonly MethodInfo PickOptionMethod = AccessTools.Method(
            typeof(Popup),
            nameof(Popup.PickOption));

        private static readonly MethodInfo AddMutationMethod = AccessTools.Method(
            typeof(Mutations),
            nameof(Mutations.AddMutation),
            new Type[] { typeof(BaseMutation), typeof(int), typeof(bool) });

        private static bool _originalFlowCompatible;

        private sealed class ChoiceSet
        {
            public List<MutationEntry> Selections;
            public List<BaseMutation> DisplayMutations;
            public List<int> ExtraLimbIndices;
        }

        private sealed class PurchaseProgress
        {
            public Mutations Mutations;
            public BaseMutation SelectedMutation;
            public bool CommitAttempted;
            public bool CommitCompleted;

            public bool SelectedMutationIsPresent()
            {
                return SelectedMutation != null
                    && Mutations?.MutationList != null
                    && Mutations.MutationList.Contains(SelectedMutation);
            }
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> ValidateOriginalFlow(
            IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> source = new List<CodeInstruction>(instructions);
            _originalFlowCompatible = GetMutatePoolMethod != null
                && SelectionCountMethod != null
                && ChimeraRollCountMethod != null
                && PickOptionMethod != null
                && AddMutationMethod != null
                && CountCalls(source, GetMutatePoolMethod) == 1
                && CountCalls(source, SelectionCountMethod) == 1
                && CountCalls(source, ChimeraRollCountMethod) == 1
                && CountCalls(source, PickOptionMethod) == 1
                && CountCalls(source, AddMutationMethod) == 1;

            if (!_originalFlowCompatible)
            {
                QudTweakerLog.WarnOnce(
                    "mutation-reroll-original-shape",
                    "Mutation-choice reroll was disabled because StatusScreen.BuyRandomMutation no longer matches the guarded original flow. The method was left unchanged.");
            }
            return source;
        }

        private static int CountCalls(List<CodeInstruction> instructions, MethodInfo method)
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

        [HarmonyPrefix]
        private static bool Prefix(GameObject GO, ref bool __result)
        {
            try
            {
                if (!_originalFlowCompatible
                    || !QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.MutationRerollEnabled, GO)
                    || GO.HasPart<IrritableGenome>())
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "mutation-reroll-gate",
                    "Mutation-choice reroll could not validate its player/option gate; the original choice window was retained.",
                    exception);
                return true;
            }

            PurchaseProgress progress = new PurchaseProgress
            {
                Mutations = GO.GetPart<Mutations>()
            };
            if (progress.Mutations == null)
            {
                QudTweakerLog.WarnOnce(
                    "mutation-reroll-missing-part",
                    "Mutation-choice reroll found no Mutations part; the original choice window was retained.");
                return true;
            }

            try
            {
                __result = BuyRandomMutationWithRerolls(GO, progress);
                return false;
            }
            catch (Exception exception)
            {
                if (!progress.CommitAttempted)
                {
                    QudTweakerLog.WarnOnce(
                        "mutation-reroll-precommit",
                        "Mutation-choice reroll failed before applying a mutation; control was returned to the original game flow.",
                        exception);
                    return true;
                }

                // Never call the original purchase flow after mutation application may
                // have started: doing so could grant a second mutation or double-charge.
                __result = progress.CommitCompleted || progress.SelectedMutationIsPresent();
                QudTweakerLog.Error(
                    "Mutation-choice reroll encountered an error during mutation application; the original flow was suppressed to avoid a duplicate grant.",
                    exception);
                return false;
            }
        }

        private static bool BuyRandomMutationWithRerolls(GameObject GO, PurchaseProgress progress)
        {
            ChoiceSet choices = BuildChoiceSet(GO, progress.Mutations);
            string mutationTerm = GetMutationTermEvent.GetFor(GO);

            while (true)
            {
                if (choices.Selections.Count <= 0)
                {
                    Popup.Show("You have all available " + Grammar.Pluralize(mutationTerm) + ".");
                    return false;
                }

                int selectedIndex;
                BaseMutation selectedMutation = PickMutationOrReroll(
                    GO,
                    choices,
                    mutationTerm,
                    out selectedIndex);
                if (selectedMutation == null)
                {
                    choices = BuildChoiceSet(GO, progress.Mutations);
                    continue;
                }

                Popup.Show(
                    "You gain " + selectedMutation.GetDisplayName() + "!",
                    null,
                    "Sounds/Misc/sfx_characterMod_mutation_positive");

                progress.SelectedMutation = selectedMutation;
                progress.CommitAttempted = true;
                progress.Mutations.AddMutation(selectedMutation);
                progress.CommitCompleted = true;

                RunOriginalPostMutationEffects(
                    GO,
                    progress.Mutations,
                    choices,
                    selectedIndex,
                    mutationTerm);
                return true;
            }
        }

        private static ChoiceSet BuildChoiceSet(GameObject GO, Mutations mutations)
        {
            List<MutationEntry> selections = mutations.GetMutatePool();
            GO.WithSeededRandom(
                delegate(System.Random rng)
                {
                    selections.ShuffleInPlace(rng);
                },
                SeedChannel);

            int targetSelectionCount = GlobalConfig.GetIntSetting("RandomBuyMutationCount", 3);
            targetSelectionCount = GetRandomBuyMutationCountEvent.GetFor(GO, targetSelectionCount);

            if (selections.Count > targetSelectionCount)
            {
                List<MutationEntry> preferred = new List<MutationEntry>(
                    selections.Where(delegate(MutationEntry entry)
                    {
                        return entry.Cost >= 2;
                    }));
                if (preferred.Count < targetSelectionCount)
                {
                    int filler = targetSelectionCount - preferred.Count;
                    preferred.AddRange(
                        selections.Where(delegate(MutationEntry entry)
                        {
                            return entry.Cost < 2 && filler-- > 0;
                        }));
                }
                selections = preferred;
            }
            if (selections.Count > targetSelectionCount)
            {
                selections.RemoveRange(targetSelectionCount, selections.Count - targetSelectionCount);
            }

            List<int> extraLimbIndices = new List<int>();
            if (GO.IsChimera())
            {
                int rolls = GetRandomBuyChimericBodyPartRollsEvent.GetFor(GO, 1);
                for (int i = 0; i < rolls; i++)
                {
                    GO.WithSeededRandom(
                        delegate(System.Random rng)
                        {
                            extraLimbIndices.Add(rng.Next(0, targetSelectionCount));
                        },
                        SeedChannel);
                }
            }

            List<BaseMutation> displayMutations = new List<BaseMutation>(selections.Count);
            for (int i = 0; i < selections.Count; i++)
            {
                displayMutations.Add(EntryMutationProperty.GetValue(selections[i], null) as BaseMutation);
            }

            return new ChoiceSet
            {
                Selections = selections,
                DisplayMutations = displayMutations,
                ExtraLimbIndices = extraLimbIndices
            };
        }

        private static BaseMutation PickMutationOrReroll(
            GameObject GO,
            ChoiceSet choices,
            string mutationTerm,
            out int selectedIndex)
        {
            string[] options = new string[choices.Selections.Count + 1];
            for (int i = 0; i < choices.Selections.Count; i++)
            {
                BaseMutation mutation = choices.DisplayMutations[i];
                options[i] = "{{W|" + mutation.GetDisplayName() + "}}"
                    + (choices.ExtraLimbIndices.Contains(i) ? "{{G| + grow a new body part}}" : "")
                    + " {{y|- " + mutation.GetDescription() + "}}\n"
                    + mutation.GetLevelText(1);
            }
            int rerollIndex = choices.Selections.Count;
            options[rerollIndex] = "{{C|Reroll choices}} {{y|- discard these choices and generate a new set}}";

            selectedIndex = 0;
            while (true)
            {
                selectedIndex = Popup.PickOption(
                    "",
                    "Choose " + Grammar.A(mutationTerm) + ".",
                    "",
                    "Sounds/Misc/sfx_characterMod_mutation_windowPopup",
                    options,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    1,
                    78,
                    selectedIndex);

                if (selectedIndex == rerollIndex)
                {
                    return null;
                }
                if (selectedIndex < 0)
                {
                    // The original window disallows escape. Preserve that behavior if
                    // another UI layer nevertheless reports a negative selection.
                    selectedIndex = 0;
                    continue;
                }
                if (selectedIndex >= choices.Selections.Count)
                {
                    throw new InvalidOperationException("Mutation choice returned an out-of-range option index.");
                }

                BaseMutation selectedMutation = choices.Selections[selectedIndex].CreateInstance();
                if (!selectedMutation.Variant.IsNullOrEmpty()
                    || !selectedMutation.HasVariants
                    || !selectedMutation.CanSelectVariant)
                {
                    return selectedMutation;
                }

                selectedMutation.SelectVariant(GO);
                if (!selectedMutation.Variant.IsNullOrEmpty())
                {
                    return selectedMutation;
                }
            }
        }

        private static void RunOriginalPostMutationEffects(
            GameObject GO,
            Mutations mutations,
            ChoiceSet choices,
            int selectedIndex,
            string mutationTerm)
        {
            try
            {
                BaseMutation displayMutation = choices.DisplayMutations[selectedIndex];
                if (!GO.HasEffect<Dominated>())
                {
                    string terrain = The.Player.CurrentZone?.GetTerrainDisplayName();
                    terrain = !terrain.IsNullOrEmpty() ? "around " + terrain : "under the salt sun";
                    JournalAPI.AddAccomplishment(
                        "Your genome destabilized and you gained the " + displayMutation.GetDisplayName() + " " + mutationTerm + ".",
                        HistoricStringExpander.ExpandString(
                            "<spice.commonPhrases.oneStarryNight.!random.capitalize>, =name= manifested a latent power inside "
                            + GO.GetPronounProvider().Objective
                            + " and joined the divine ranks of "
                            + displayMutation.GetBearerDescription()
                            + "."),
                        "While wandering "
                            + terrain
                            + ", =name= stumbled upon a clan of "
                            + displayMutation.GetBearerDescription()
                            + ". Because of "
                            + Grammar.MakePossessive(The.Player.BaseDisplayNameStripped)
                            + " <spice.elements."
                            + The.Player.GetMythicDomain()
                            + ".quality.!random>, they accepted "
                            + The.Player.GetPronounProvider().Objective
                            + " into their fold and taught "
                            + The.Player.GetPronounProvider().Objective
                            + " their secrets.",
                        null,
                        "general",
                        MuralCategory.BodyExperienceGood,
                        MuralWeight.Medium,
                        null,
                        -1L);
                }
                if (choices.ExtraLimbIndices.Contains(selectedIndex))
                {
                    mutations.AddChimericBodyPart();
                }
                MetricsManager.LogEvent("Gameplay:Mutation:Purchase:" + displayMutation.Name);
            }
            catch (Exception exception)
            {
                MetricsManager.LogException("Post AddMutation", exception);
            }
        }
    }
}
