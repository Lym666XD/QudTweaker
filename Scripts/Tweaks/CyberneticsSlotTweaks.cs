using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using XRL.UI;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Parts;

namespace QudTweaker
{
    internal enum CyberneticLocationRisk
    {
        Standard,
        Nonstandard,
        Dangerous
    }

    internal static class NonstandardCyberneticsSupport
    {
        private static readonly FieldInfo ImplantField = AccessTools.Field(
            typeof(CyberneticsScreenInstallLocation),
            "Implant");

        private static readonly FieldInfo SlotsField = AccessTools.Field(
            typeof(CyberneticsScreenInstallLocation),
            "Slots");

        internal static bool Enabled =>
            QudTweakerFeatureGate.CanRun(QudTweakerOptions.NonstandardCyberneticsSlotsEnabled);

        internal static GameObject GetImplant(CyberneticsScreenInstallLocation screen)
        {
            return ImplantField?.GetValue(screen) as GameObject;
        }

        internal static List<BodyPart> GetSlots()
        {
            return SlotsField?.GetValue(null) as List<BodyPart>;
        }

        internal static HashSet<string> GetDeclaredSlotTypes(GameObject implant)
        {
            HashSet<string> result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string slots = implant?.GetPart<CyberneticsBaseItem>()?.Slots;
            if (string.IsNullOrWhiteSpace(slots))
            {
                return result;
            }

            string[] entries = slots.Split(',');
            for (int index = 0; index < entries.Length; index++)
            {
                string entry = entries[index]?.Trim();
                if (!string.IsNullOrEmpty(entry))
                {
                    result.Add(entry);
                }
            }
            return result;
        }

        internal static bool IsNonstandard(GameObject implant, BodyPart part)
        {
            if (implant == null || part == null)
            {
                return false;
            }
            return !GetDeclaredSlotTypes(implant).Contains(part.Type);
        }

        internal static bool IsDangerous(GameObject implant)
        {
            if (implant == null)
            {
                return false;
            }

            return implant.HasTagOrProperty("CyberneticsModifiesAnatomy")
                || implant.HasTagOrProperty("CyberneticsNoRemove")
                || implant.HasTagOrProperty("CyberneticsUsesEqSlot")
                || implant.HasPart("CyberneticsFistReplacement")
                || implant.HasPart("CyberneticsGraftedMirrorArm")
                || implant.HasPart("CyberneticsMagneticCore")
                || implant.HasPart("CyberneticsEquipmentRack")
                || implant.HasPart("CyberneticsGunRack")
                || implant.HasPart("CyberneticsMotorizedTreads");
        }

        internal static CyberneticLocationRisk Classify(GameObject implant, BodyPart part)
        {
            if (!IsNonstandard(implant, part))
            {
                return CyberneticLocationRisk.Standard;
            }
            return IsDangerous(implant)
                ? CyberneticLocationRisk.Dangerous
                : CyberneticLocationRisk.Nonstandard;
        }

        internal static string BuildOptionLabel(
            BodyPart part,
            GameObject existing,
            CyberneticLocationRisk risk)
        {
            string label = part.Name;
            if (existing != null)
            {
                if (existing.HasTagOrProperty("CyberneticsDestroyOnRemoval"))
                {
                    label += " {{R|[destroyed on uninstall]}}";
                }
                label += " [will replace " + existing.BaseKnownDisplayName + "]";
            }

            if (risk == CyberneticLocationRisk.Dangerous)
            {
                label += " {{R|[DANGEROUS nonstandard]}}";
            }
            else
            {
                label += " {{Y|[nonstandard]}}";
            }
            return label;
        }
    }

    [HarmonyPatch(typeof(CyberneticsScreenInstallLocation), "OnUpdate")]
    internal static class NonstandardCyberneticsLocationListPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CyberneticsScreenInstallLocation __instance)
        {
            try
            {
                if (!NonstandardCyberneticsSupport.Enabled
                    || __instance?.Terminal?.Subject?.Body == null)
                {
                    return;
                }

                GameObject implant = NonstandardCyberneticsSupport.GetImplant(__instance);
                List<BodyPart> slots = NonstandardCyberneticsSupport.GetSlots();
                if (implant == null || slots == null || __instance.Options == null)
                {
                    return;
                }

                string cancelOption = "<cancel operation, return to main menu>";
                bool hadCancelOption = false;
                int finalIndex = __instance.Options.Count - 1;
                if (finalIndex >= 0
                    && __instance.Options[finalIndex].IndexOf(
                        "cancel operation",
                        StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    cancelOption = __instance.Options[finalIndex];
                    hadCancelOption = true;
                }

                HashSet<string> declared = NonstandardCyberneticsSupport.GetDeclaredSlotTypes(implant);
                List<BodyPart> bodyParts = __instance.Terminal.Subject.Body.GetParts();
                List<BodyPart> additions = new List<BodyPart>();
                List<string> additionLabels = new List<string>();
                for (int index = 0; index < bodyParts.Count; index++)
                {
                    BodyPart part = bodyParts[index];
                    if (part == null
                        || slots.Contains(part)
                        || declared.Contains(part.Type)
                        || !part.CanReceiveCyberneticImplant())
                    {
                        continue;
                    }

                    GameObject existing = part.Cybernetics;
                    if (existing != null
                        && existing.HasTagOrProperty("CyberneticsNoRemove"))
                    {
                        continue;
                    }

                    CyberneticLocationRisk risk = NonstandardCyberneticsSupport.Classify(
                        implant,
                        part);
                    additions.Add(part);
                    additionLabels.Add(
                        NonstandardCyberneticsSupport.BuildOptionLabel(part, existing, risk));
                }

                if (hadCancelOption)
                {
                    __instance.Options.RemoveAt(finalIndex);
                }
                slots.AddRange(additions);
                __instance.Options.AddRange(additionLabels);
                __instance.Options.Add(cancelOption);
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "nonstandard-cybernetics-list",
                    "Could not add nonstandard cybernetic implant locations; the original location list remains usable.",
                    exception);
            }
        }
    }

    [HarmonyPatch(typeof(CyberneticsScreenInstallLocation), nameof(CyberneticsScreenInstallLocation.Activate))]
    internal static class DangerousCyberneticsLocationConfirmationPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(CyberneticsScreenInstallLocation __instance)
        {
            try
            {
                if (!NonstandardCyberneticsSupport.Enabled || __instance?.Terminal == null)
                {
                    return true;
                }

                List<BodyPart> slots = NonstandardCyberneticsSupport.GetSlots();
                int selected = __instance.Terminal.Selected;
                if (slots == null || selected < 0 || selected >= slots.Count)
                {
                    return true;
                }

                GameObject implant = NonstandardCyberneticsSupport.GetImplant(__instance);
                BodyPart part = slots[selected];
                if (NonstandardCyberneticsSupport.Classify(implant, part)
                    != CyberneticLocationRisk.Dangerous)
                {
                    return true;
                }

                string implantName = implant?.DisplayNameOnlyStripped ?? "this cybernetic";
                string partName = part?.Name ?? "this body part";
                return Popup.ShowYesNo(
                        "{{R|Dangerous nonstandard implant location}}"
                        + Environment.NewLine + Environment.NewLine
                        + "Install " + implantName + " in " + partName + " anyway?"
                        + Environment.NewLine + Environment.NewLine
                        + "This implant changes anatomy, cannot normally be removed, or occupies an equipment slot. In the wrong body part it may remove or replace anatomy, block unexpected equipment, behave incorrectly, or be difficult to undo.")
                    == DialogResult.Yes;
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "nonstandard-cybernetics-confirmation",
                    "The dangerous cybernetic-location confirmation failed closed; installation was not attempted.",
                    exception);
                return false;
            }
        }
    }

    [HarmonyPatch(typeof(GameObject), nameof(GameObject.IsEquippedProperly), new Type[] { typeof(BodyPart) })]
    internal static class InstalledNonstandardCyberneticsEffectPatch
    {
        [HarmonyPostfix]
        private static void Postfix(
            GameObject __instance,
            BodyPart ProspectivelyCheckAgainstPart,
            ref bool __result)
        {
            try
            {
                if (__result
                    || !NonstandardCyberneticsSupport.Enabled
                    || __instance == null)
                {
                    return;
                }

                CyberneticsBaseItem cybernetics = __instance.GetPart<CyberneticsBaseItem>();
                GameObject implantee = cybernetics?.ImplantedOn;
                BodyPart installedPart = implantee?.FindCybernetics(__instance);
                if (installedPart != null
                    && (ProspectivelyCheckAgainstPart == null
                        || ReferenceEquals(ProspectivelyCheckAgainstPart, installedPart)))
                {
                    __result = true;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "nonstandard-cybernetics-effect",
                    "Could not extend equipped checks for a nonstandard cybernetic; the original equipped result was preserved.",
                    exception);
            }
        }
    }
}
