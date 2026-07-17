using System;
using System.Collections.Generic;
using System.Text;
using XRL;
using XRL.UI;
using XRL.Wish;
using XRL.World;

namespace QudTweaker
{
    [HasWishCommand]
    internal static class SafeRespecCommands
    {
        private const int PreviewListLimit = 10;

        [WishCommand(Command = "qudtweaker:safe-respec")]
        public static bool OpenSafeRespec()
        {
            try
            {
                QudTweakerBootstrap.EnsureInitialized("Safe Respec wish");

                SafeRespecPlan plan;
                string error;
                if (!SafeRespecPlanner.TryBuild(The.Player, out plan, out error))
                {
                    Popup.ShowFail(error);
                    return true;
                }

                string preview = BuildPreview(plan);
                if (plan.Removable.Count == 0)
                {
                    Popup.Show(preview + Environment.NewLine
                        + Environment.NewLine
                        + "There are no currently removable catalog skills. No SP was added.");
                    return true;
                }

                if (Popup.ShowYesNo(preview + Environment.NewLine
                    + Environment.NewLine
                    + "{{R|This is a cheat respec.}} Every listed removable skill is converted "
                    + "at its current catalog Cost, including skills from character creation, NPCs, "
                    + "training books, and other free or permanent sources. Historical costs and "
                    + "one-time rewards are not restored."
                    + Environment.NewLine
                    + Environment.NewLine
                    + "Remove these skills and add the refund to SP BaseValue?")
                    != DialogResult.Yes)
                {
                    return true;
                }

                SafeRespecExecutionResult result = SafeRespecPlanner.Execute(plan);
                if (!string.IsNullOrEmpty(result.FatalError)
                    && result.RemovedTotal == 0
                    && result.UnpaidRefund == 0)
                {
                    Popup.ShowFail(result.FatalError);
                    return true;
                }

                string summary = BuildResultSummary(plan.Player, result);
                if (!string.IsNullOrEmpty(result.FatalError) || result.Failures.Count > 0)
                {
                    Popup.ShowFail(summary);
                }
                else
                {
                    Popup.Show(summary);
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.Error("Safe Respec stopped after an unexpected error.", exception);
                Popup.ShowFail(
                    "Safe Respec stopped after an unexpected error. Inspect the current skills and SP "
                    + "before saving; see QudTweaker.log for details: " + exception.Message);
            }
            return true;
        }

        private static string BuildPreview(SafeRespecPlan plan)
        {
            int trees = 0;
            int powers = 0;
            int zeroCost = 0;
            for (int index = 0; index < plan.Removable.Count; index++)
            {
                SafeRespecPlanItem item = plan.Removable[index];
                if (item.IsPower)
                {
                    powers++;
                }
                else
                {
                    trees++;
                }
                if (item.Cost == 0)
                {
                    zeroCost++;
                }
            }

            StringBuilder text = new StringBuilder();
            text.AppendLine("{{W|QudTweaker: Safe Respec preview}}");
            text.AppendLine();
            text.AppendLine("Remove: " + trees + " skill trees and " + powers + " powers"
                + " (" + zeroCost + " zero-cost)");
            text.AppendLine("Estimated refund: {{G|" + plan.EstimatedRefund + " SP}}");
            text.AppendLine("Current externally protected: " + plan.Protected.Count);
            text.AppendLine("Unknown or ambiguous entries skipped: " + plan.Skipped.Count);

            if (plan.Protected.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("{{Y|Protected current providers (refund 0):}}");
                AppendProtectedItems(text, plan);
            }

            if (plan.Skipped.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("{{y|Skipped entries (refund 0):}}");
                AppendSkippedItems(text, plan.Skipped);
            }

            if (plan.Providers?.Warnings.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("{{R|Provider scan warnings: "
                    + plan.Providers.Warnings.Count
                    + ". Some current temporary providers may be missing; see QudTweaker.log.}}");
            }
            return text.ToString().TrimEnd();
        }

        private static void AppendProtectedItems(
            StringBuilder text,
            SafeRespecPlan plan)
        {
            int count = Math.Min(PreviewListLimit, plan.Protected.Count);
            for (int index = 0; index < count; index++)
            {
                SafeRespecPlanItem item = plan.Protected[index];
                text.AppendLine("- " + item.DisplayName + " ["
                    + plan.Providers.Describe(item.ClassName) + "]");
            }
            AppendRemainder(text, plan.Protected.Count - count);
        }

        private static void AppendSkippedItems(
            StringBuilder text,
            List<SafeRespecSkippedItem> skipped)
        {
            int count = Math.Min(PreviewListLimit, skipped.Count);
            for (int index = 0; index < count; index++)
            {
                text.AppendLine("- " + skipped[index].ClassName
                    + " [" + skipped[index].Reason + "]");
            }
            AppendRemainder(text, skipped.Count - count);
        }

        private static string BuildResultSummary(
            GameObject player,
            SafeRespecExecutionResult result)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("{{W|QudTweaker: Safe Respec result}}");
            text.AppendLine();
            text.AppendLine("Removed: " + result.RemovedTrees + " skill trees and "
                + result.RemovedPowers + " powers"
                + " (" + result.RemovedZeroCost + " zero-cost)");
            text.AppendLine("SP refunded: {{G|" + result.RefundedSkillPoints + "}}");

            try
            {
                Statistic skillPoints = player?.GetStat("SP");
                if (skillPoints != null)
                {
                    text.AppendLine("Current available SP: " + skillPoints.Value);
                }
            }
            catch
            {
            }

            if (result.ProtectedAtExecution.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("{{Y|Newly/currently protected during execution:}}");
                AppendStrings(text, result.ProtectedAtExecution);
            }
            if (result.AlreadyAbsent.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("Already absent before removal: "
                    + result.AlreadyAbsent.Count);
            }
            if (result.Failures.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("{{R|Removal failures:}}");
                AppendStrings(text, result.Failures);
            }
            if (result.Warnings.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("{{Y|Warnings: " + result.Warnings.Count
                    + " (see QudTweaker.log)}}");
            }
            if (result.UnpaidRefund > 0)
            {
                text.AppendLine();
                text.AppendLine("{{R|URGENT: " + result.UnpaidRefund
                    + " SP could not be added after successful removals.}}");
            }
            if (!string.IsNullOrEmpty(result.FatalError))
            {
                text.AppendLine();
                text.AppendLine("{{R|" + result.FatalError + "}}");
            }
            return text.ToString().TrimEnd();
        }

        private static void AppendStrings(StringBuilder text, List<string> entries)
        {
            int count = Math.Min(PreviewListLimit, entries.Count);
            for (int index = 0; index < count; index++)
            {
                text.AppendLine("- " + entries[index]);
            }
            AppendRemainder(text, entries.Count - count);
        }

        private static void AppendRemainder(StringBuilder text, int remainder)
        {
            if (remainder > 0)
            {
                text.AppendLine("- ... and " + remainder + " more");
            }
        }
    }
}
