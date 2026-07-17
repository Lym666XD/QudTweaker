using System;
using System.Collections.Generic;
using XRL;
using XRL.World;
using XRL.World.Parts.Skill;
using XRL.World.Skills;

namespace QudTweaker
{
    internal sealed class SafeRespecPlanItem
    {
        public readonly BaseSkill Skill;
        public readonly IBaseSkillEntry Entry;
        public readonly string ClassName;
        public readonly string DisplayName;
        public readonly int Cost;
        public readonly bool IsPower;

        public SafeRespecPlanItem(
            BaseSkill skill,
            IBaseSkillEntry entry,
            string className,
            int cost)
        {
            Skill = skill;
            Entry = entry;
            ClassName = className;
            DisplayName = string.IsNullOrWhiteSpace(entry?.Name)
                ? className
                : entry.Name;
            Cost = cost;
            IsPower = entry is PowerEntry;
        }
    }

    internal sealed class SafeRespecSkippedItem
    {
        public readonly string ClassName;
        public readonly string Reason;

        public SafeRespecSkippedItem(string className, string reason)
        {
            ClassName = string.IsNullOrWhiteSpace(className) ? "unknown skill" : className;
            Reason = reason ?? "unknown reason";
        }
    }

    internal sealed class SafeRespecPlan
    {
        public readonly GameObject Player;
        public readonly XRL.World.Parts.Skills SkillsPart;
        public readonly Statistic SkillPoints;
        public readonly List<SafeRespecPlanItem> KnownItems = new List<SafeRespecPlanItem>();
        public readonly List<SafeRespecPlanItem> Removable = new List<SafeRespecPlanItem>();
        public readonly List<SafeRespecPlanItem> Protected = new List<SafeRespecPlanItem>();
        public readonly List<SafeRespecSkippedItem> Skipped = new List<SafeRespecSkippedItem>();
        public ActiveSkillProviderSnapshot Providers;
        public long EstimatedRefund;

        public SafeRespecPlan(
            GameObject player,
            XRL.World.Parts.Skills skillsPart,
            Statistic skillPoints)
        {
            Player = player;
            SkillsPart = skillsPart;
            SkillPoints = skillPoints;
        }
    }

    internal sealed class SafeRespecExecutionResult
    {
        public int RemovedTrees;
        public int RemovedPowers;
        public int RemovedZeroCost;
        public int RefundedSkillPoints;
        public long UnpaidRefund;
        public string FatalError;
        public readonly List<string> ProtectedAtExecution = new List<string>();
        public readonly List<string> AlreadyAbsent = new List<string>();
        public readonly List<string> Failures = new List<string>();
        public readonly List<string> Warnings = new List<string>();

        public int RemovedTotal => RemovedTrees + RemovedPowers;
    }

    internal static class SafeRespecPlanner
    {
        public static bool TryBuild(
            GameObject player,
            out SafeRespecPlan plan,
            out string error)
        {
            plan = null;
            error = null;

            try
            {
                if (player == null)
                {
                    error = "No active player body is available.";
                    return false;
                }
                if (!player.IsOriginalPlayerBody())
                {
                    error = "Return to the original player body before using Safe Respec.";
                    return false;
                }

                XRL.World.Parts.Skills skillsPart =
                    player.GetPart<XRL.World.Parts.Skills>();
                if (skillsPart?.SkillList == null)
                {
                    error = "The original player body has no readable Skills list.";
                    return false;
                }

                Statistic skillPoints = player.GetStat("SP");
                if (skillPoints == null)
                {
                    error = "The original player body has no SP statistic.";
                    return false;
                }

                SkillFactory factory = SkillFactory.Factory;
                if (factory == null)
                {
                    error = "The base-game skill catalog is unavailable.";
                    return false;
                }

                plan = new SafeRespecPlan(player, skillsPart, skillPoints);
                BuildKnownAndSkippedItems(plan, factory);

                List<string> knownClasses = new List<string>();
                for (int index = 0; index < plan.KnownItems.Count; index++)
                {
                    knownClasses.Add(plan.KnownItems[index].ClassName);
                }

                plan.Providers = ActiveSkillProviderScanner.Scan(player, knownClasses);
                ApplyVanillaRemovalProtectionClosure(plan.KnownItems, plan.Providers);

                for (int index = 0; index < plan.KnownItems.Count; index++)
                {
                    SafeRespecPlanItem item = plan.KnownItems[index];
                    if (plan.Providers.Protects(item.ClassName))
                    {
                        plan.Protected.Add(item);
                    }
                    else
                    {
                        plan.Removable.Add(item);
                        plan.EstimatedRefund += item.Cost;
                    }
                }

                plan.Removable.Sort(CompareRemovalOrder);
                plan.Protected.Sort(CompareDisplayOrder);
                plan.Skipped.Sort((left, right) => string.Compare(
                    left.ClassName,
                    right.ClassName,
                    StringComparison.OrdinalIgnoreCase));
                return true;
            }
            catch (Exception exception)
            {
                plan = null;
                error = "Safe Respec could not inspect the current skills: " + exception.Message;
                QudTweakerLog.Error("Safe Respec planning failed.", exception);
                return false;
            }
        }

        public static SafeRespecExecutionResult Execute(SafeRespecPlan plan)
        {
            SafeRespecExecutionResult result = new SafeRespecExecutionResult();
            if (plan == null || plan.Player == null)
            {
                result.FatalError = "The Safe Respec plan is unavailable.";
                return result;
            }

            GameObject player;
            try
            {
                player = The.Player;
            }
            catch (Exception exception)
            {
                result.FatalError = "The active player body could not be rechecked: " + exception.Message;
                return result;
            }

            if (!ReferenceEquals(player, plan.Player) || !player.IsOriginalPlayerBody())
            {
                result.FatalError = "The active original player body changed after the preview. Nothing was changed.";
                return result;
            }

            XRL.World.Parts.Skills skillsPart =
                player.GetPart<XRL.World.Parts.Skills>();
            Statistic skillPoints = player.GetStat("SP");
            if (!ReferenceEquals(skillsPart, plan.SkillsPart)
                || !ReferenceEquals(skillPoints, plan.SkillPoints)
                || skillsPart?.SkillList == null
                || skillPoints == null)
            {
                result.FatalError = "The player's Skills or SP state changed after the preview. Nothing was changed.";
                return result;
            }

            List<string> knownClasses = new List<string>();
            for (int index = 0; index < plan.KnownItems.Count; index++)
            {
                knownClasses.Add(plan.KnownItems[index].ClassName);
            }
            ActiveSkillProviderSnapshot currentProviders =
                ActiveSkillProviderScanner.Scan(player, knownClasses);
            ApplyVanillaRemovalProtectionClosure(plan.KnownItems, currentProviders);
            result.Warnings.AddRange(currentProviders.Warnings);

            List<SafeRespecPlanItem> executable = new List<SafeRespecPlanItem>();
            long maximumRefund = 0;
            for (int index = 0; index < plan.Removable.Count; index++)
            {
                SafeRespecPlanItem item = plan.Removable[index];
                if (currentProviders.Protects(item.ClassName))
                {
                    result.ProtectedAtExecution.Add(
                        item.ClassName + " (" + currentProviders.Describe(item.ClassName) + ")");
                    continue;
                }
                if (FindCurrentSkill(skillsPart, item.ClassName) == null)
                {
                    result.AlreadyAbsent.Add(item.ClassName);
                    continue;
                }
                executable.Add(item);
                maximumRefund += item.Cost;
            }

            if (maximumRefund > int.MaxValue
                || (long)skillPoints.BaseValue + maximumRefund > int.MaxValue)
            {
                result.FatalError = "The refund would overflow the SP BaseValue. Nothing was changed.";
                return result;
            }

            long successfulRefund = 0;
            for (int index = 0; index < executable.Count; index++)
            {
                SafeRespecPlanItem item = executable[index];
                BaseSkill current = FindCurrentSkill(skillsPart, item.ClassName);
                if (current == null)
                {
                    result.AlreadyAbsent.Add(item.ClassName);
                    continue;
                }

                Exception removalException = null;
                try
                {
                    skillsPart.RemoveSkill(current);
                }
                catch (Exception exception)
                {
                    removalException = exception;
                }

                bool absentFromList = FindCurrentSkill(skillsPart, item.ClassName) == null;
                bool absentFromBody = false;
                try
                {
                    absentFromBody = !player.HasSkill(item.ClassName);
                }
                catch (Exception exception)
                {
                    if (removalException == null)
                    {
                        removalException = exception;
                    }
                }

                if (absentFromList && absentFromBody)
                {
                    successfulRefund += item.Cost;
                    if (item.IsPower)
                    {
                        result.RemovedPowers++;
                    }
                    else
                    {
                        result.RemovedTrees++;
                    }
                    if (item.Cost == 0)
                    {
                        result.RemovedZeroCost++;
                    }
                    if (removalException != null)
                    {
                        string warning = item.ClassName
                            + " was removed, but its removal handler also reported: "
                            + removalException.Message;
                        result.Warnings.Add(warning);
                        QudTweakerLog.Warn("Safe Respec: " + warning);
                    }
                }
                else
                {
                    string failure = item.ClassName + " remained after the removal attempt";
                    if (removalException != null)
                    {
                        failure += ": " + removalException.Message;
                    }
                    result.Failures.Add(failure);
                    QudTweakerLog.Warn("Safe Respec: " + failure);
                }
            }

            if (successfulRefund > 0)
            {
                try
                {
                    skillPoints.BaseValue = checked(
                        skillPoints.BaseValue + (int)successfulRefund);
                    result.RefundedSkillPoints = (int)successfulRefund;
                }
                catch (Exception exception)
                {
                    result.UnpaidRefund = successfulRefund;
                    result.FatalError = "Skills were removed, but adding the SP refund failed: "
                        + exception.Message;
                    QudTweakerLog.Error(
                        "Safe Respec removed skills but could not add "
                        + successfulRefund + " SP.",
                        exception);
                }
            }

            QudTweakerLog.Info(
                "Safe Respec completed: removed " + result.RemovedTotal
                + " skill entries (" + result.RemovedZeroCost + " zero-cost), refunded "
                + result.RefundedSkillPoints + " SP, protected at execution "
                + result.ProtectedAtExecution.Count + ", failures " + result.Failures.Count + ".");
            return result;
        }

        private static void BuildKnownAndSkippedItems(
            SafeRespecPlan plan,
            SkillFactory factory)
        {
            Dictionary<string, BaseSkill> unique =
                new Dictionary<string, BaseSkill>(StringComparer.Ordinal);
            HashSet<string> duplicates = new HashSet<string>(StringComparer.Ordinal);
            List<BaseSkill> snapshot = new List<BaseSkill>(plan.SkillsPart.SkillList);

            for (int index = 0; index < snapshot.Count; index++)
            {
                BaseSkill skill = snapshot[index];
                if (skill == null)
                {
                    continue;
                }

                string className = skill.GetType().Name;
                if (string.IsNullOrWhiteSpace(className))
                {
                    plan.Skipped.Add(new SafeRespecSkippedItem(
                        "unknown skill",
                        "runtime Class name is empty"));
                    continue;
                }

                if (unique.ContainsKey(className))
                {
                    duplicates.Add(className);
                }
                else
                {
                    unique.Add(className, skill);
                }
            }

            foreach (KeyValuePair<string, BaseSkill> pair in unique)
            {
                string className = pair.Key;
                if (duplicates.Contains(className))
                {
                    plan.Skipped.Add(new SafeRespecSkippedItem(
                        className,
                        "duplicate runtime parts; skipped to avoid duplicate removal/refund"));
                    continue;
                }

                IBaseSkillEntry entry;
                if (!factory.TryGetFirstEntry(className, out entry) || entry == null)
                {
                    plan.Skipped.Add(new SafeRespecSkippedItem(
                        className,
                        "not found in the current Skills.xml catalog"));
                    continue;
                }
                if (!(entry is SkillEntry) && !(entry is PowerEntry))
                {
                    plan.Skipped.Add(new SafeRespecSkippedItem(
                        className,
                        "catalog entry is not a skill tree or power"));
                    continue;
                }

                int cost;
                string reason;
                if (!TryResolveUnambiguousCost(factory, className, entry, out cost, out reason))
                {
                    plan.Skipped.Add(new SafeRespecSkippedItem(className, reason));
                    continue;
                }
                plan.KnownItems.Add(new SafeRespecPlanItem(
                    pair.Value,
                    entry,
                    className,
                    cost));
            }

            plan.KnownItems.Sort(CompareDisplayOrder);
        }

        private static bool TryResolveUnambiguousCost(
            SkillFactory factory,
            string className,
            IBaseSkillEntry fallback,
            out int cost,
            out string reason)
        {
            cost = 0;
            reason = null;
            List<IBaseSkillEntry> entries;
            if (factory.EntriesByClass == null
                || !factory.EntriesByClass.TryGetValue(className, out entries)
                || entries == null
                || entries.Count == 0)
            {
                if (fallback.Cost < 0)
                {
                    reason = "catalog Cost is negative";
                    return false;
                }
                cost = fallback.Cost;
                return true;
            }

            bool found = false;
            int resolvedCost = 0;
            for (int index = 0; index < entries.Count; index++)
            {
                IBaseSkillEntry entry = entries[index];
                if (entry == null)
                {
                    continue;
                }
                if (entry.Cost < 0)
                {
                    reason = "catalog Cost is negative";
                    return false;
                }
                if (!found)
                {
                    resolvedCost = entry.Cost;
                    found = true;
                }
                else if (resolvedCost != entry.Cost)
                {
                    reason = "the same runtime Class has different current Costs";
                    return false;
                }
            }

            if (!found)
            {
                reason = "catalog entry list is empty";
                return false;
            }
            cost = resolvedCost;
            return true;
        }

        private static void ApplyVanillaRemovalProtectionClosure(
            List<SafeRespecPlanItem> items,
            ActiveSkillProviderSnapshot providers)
        {
            if (items == null || providers == null)
            {
                return;
            }

            bool changed;
            do
            {
                changed = false;
                for (int index = 0; index < items.Count; index++)
                {
                    SafeRespecPlanItem item = items[index];
                    SkillEntry tree = item.Entry as SkillEntry;
                    if (tree != null
                        && providers.Protects(item.ClassName)
                        && tree.PowerList != null)
                    {
                        for (int powerIndex = 0; powerIndex < tree.PowerList.Count; powerIndex++)
                        {
                            PowerEntry power = tree.PowerList[powerIndex];
                            if (power == null
                                || power.Cost != 0
                                || string.IsNullOrWhiteSpace(power.Class)
                                || providers.Protects(power.Class))
                            {
                                continue;
                            }
                            providers.Add(
                                power.Class,
                                "vanilla removal guard for protected tree " + item.ClassName);
                            changed = true;
                        }
                    }

                    PowerEntry powerEntry = item.Entry as PowerEntry;
                    string parentClass = powerEntry?.ParentSkill?.Class;
                    if (powerEntry != null
                        && item.Cost == 0
                        && providers.Protects(item.ClassName)
                        && !string.IsNullOrWhiteSpace(parentClass)
                        && !providers.Protects(parentClass))
                    {
                        providers.Add(
                            parentClass,
                            "vanilla removal guard for protected zero-cost power "
                            + item.ClassName);
                        changed = true;
                    }
                }
            }
            while (changed);
        }

        private static BaseSkill FindCurrentSkill(
            XRL.World.Parts.Skills skillsPart,
            string className)
        {
            if (skillsPart?.SkillList == null || string.IsNullOrEmpty(className))
            {
                return null;
            }

            for (int index = 0; index < skillsPart.SkillList.Count; index++)
            {
                BaseSkill skill = skillsPart.SkillList[index];
                if (skill != null
                    && string.Equals(
                        skill.GetType().Name,
                        className,
                        StringComparison.Ordinal))
                {
                    return skill;
                }
            }
            return null;
        }

        private static int CompareRemovalOrder(
            SafeRespecPlanItem left,
            SafeRespecPlanItem right)
        {
            if (left.IsPower != right.IsPower)
            {
                return left.IsPower ? -1 : 1;
            }
            return CompareDisplayOrder(left, right);
        }

        private static int CompareDisplayOrder(
            SafeRespecPlanItem left,
            SafeRespecPlanItem right)
        {
            return string.Compare(
                left?.DisplayName,
                right?.DisplayName,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
