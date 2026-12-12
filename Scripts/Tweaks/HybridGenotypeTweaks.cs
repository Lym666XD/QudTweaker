using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json;
using XRL;
using XRL.UI;
using XRL.Wish;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    [HarmonyPatch(typeof(CyberneticsTerminal), nameof(CyberneticsTerminal.IsAuthorized), new Type[] { typeof(GameObject) })]
    internal static class HybridCyberneticsAuthorizationPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameObject Object, ref bool __result)
        {
            try
            {
                if (!__result
                    && Object?.IsOriginalPlayerBody() == true
                    && Object.IsMutant()
                    && QudTweakerFeatureGate.CanRun(QudTweakerOptions.HybridEnabled))
                {
                    __result = true;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "hybrid-cybernetics-auth",
                    "Hybrid cybernetics authorization failed open; the terminal's original answer remains active.",
                    exception);
            }
        }
    }

    [HarmonyPatch(typeof(StatusScreen), nameof(StatusScreen.TreatAsMutant), new Type[] { typeof(GameObject) })]
    internal static class HybridMutationUiPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameObject GO, ref bool __result)
        {
            try
            {
                if (!__result
                    && GO != null
                    && GO.IsOriginalPlayerBody()
                    && GO.IsTrueKin()
                    && QudTweakerFeatureGate.CanRun(QudTweakerOptions.HybridEnabled))
                {
                    __result = true;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "hybrid-mutation-ui",
                    "Hybrid mutation UI eligibility failed open; the original answer remains active.",
                    exception);
            }
        }
    }

    // Up to 2.0.211: GetLevelUpPointsEvent.GetFor returns the level-up amounts.
    [HarmonyPatch]
    internal static class HybridTrueKinLevelMutationPointPatch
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
        private static void Postfix(GameObject Actor, ref int MutationPoints)
        {
            try
            {
                if (HybridTrueKinLevelMutationPoint.Applies(Actor))
                {
                    MutationPoints += 1;
                }
            }
            catch (Exception exception)
            {
                HybridTrueKinLevelMutationPoint.WarnFailedOpen(exception);
            }
        }
    }

    // From 2.0.213 (Diaspora): Leveler.ModSP is the last step that fills the pooled
    // GetLevelUpPointsEvent before parts see it, and LevelUp then applies every
    // entry, so adding to its MutationPoints here grants the point.
    [HarmonyPatch]
    internal static class ModernHybridTrueKinLevelMutationPointPatch
    {
        private static bool Prepare()
        {
            return ProgressionApi.ModernModSP != null && ProgressionApi.ModernMutationPoints != null;
        }

        private static MethodBase TargetMethod()
        {
            return ProgressionApi.ModernModSP;
        }

        [HarmonyPostfix]
        private static void Postfix(Leveler __instance, GetLevelUpPointsEvent E)
        {
            try
            {
                if (E != null && HybridTrueKinLevelMutationPoint.Applies(__instance?.ParentObject))
                {
                    int points = (int)ProgressionApi.ModernMutationPoints.GetValue(E, null);
                    ProgressionApi.ModernMutationPoints.SetValue(E, points + 1, null);
                }
            }
            catch (Exception exception)
            {
                HybridTrueKinLevelMutationPoint.WarnFailedOpen(exception);
            }
        }
    }

    internal static class HybridTrueKinLevelMutationPoint
    {
        internal static bool Applies(GameObject actor)
        {
            return actor != null
                && actor.IsOriginalPlayerBody()
                && actor.IsTrueKin()
                && !actor.IsMutant()
                && QudTweakerFeatureGate.CanRun(QudTweakerOptions.HybridEnabled);
        }

        internal static void WarnFailedOpen(Exception exception)
        {
            QudTweakerLog.WarnOnce(
                "hybrid-level-mp",
                "True Kin level-up mutation-point support failed open.",
                exception);
        }
    }

    internal sealed class HybridGrantRecord
    {
        public bool MutantLicenseGranted { get; set; }
        public bool TrueKinMutationPointsGranted { get; set; }
    }

    internal sealed class HybridGrantStateFile
    {
        public int SchemaVersion = 1;
        public Dictionary<string, HybridGrantRecord> Games = new Dictionary<string, HybridGrantRecord>();
    }

    [HasWishCommand]
    internal static class HybridGenotypeTweaks
    {
        private static readonly object Sync = new object();
        private const string MutantGrantMarker = "QudTweaker:HybridGrant:v2:MutantLicense";
        private const string TrueKinGrantMarker = "QudTweaker:HybridGrant:v2:TrueKinMutationPoints";

        public static void OnGameLoaded()
        {
            if (!QudTweakerFeatureGate.CanRun(QudTweakerOptions.HybridEnabled))
            {
                return;
            }
            if (The.Player?.IsOriginalPlayerBody() == true && The.Player.IsTrueKin())
            {
                The.Player.RequirePart<Mutations>();
            }
        }

        [WishCommand(Command = "qudtweaker:grant-hybrid")]
        public static bool GrantHybridResources()
        {
            try
            {
                string message;
                bool success = TryGrant(The.Player, out message);
                if (success)
                {
                    Popup.Show(message);
                }
                else
                {
                    Popup.ShowFail(message);
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "hybrid-grant-wish",
                    "The hybrid one-time grant stopped safely at the Wish boundary.",
                    exception);
                Popup.ShowFail("The hybrid grant could not be completed safely. No retry marker was intentionally consumed.");
            }
            return true;
        }

        internal static bool TryGrant(GameObject player, out string message)
        {
            if (!QudTweakerFeatureGate.CanRunForPlayer(QudTweakerOptions.HybridEnabled, player))
            {
                message = "Enable QudTweaker and its Hybrid feature before using this one-time grant.";
                return false;
            }
            if (!player.IsOriginalPlayerBody())
            {
                message = "Return to the original player body before using this one-time grant.";
                return false;
            }

            lock (Sync)
            {
                if (player.IsMutant())
                {
                    if (HasGrantMarker(player, MutantGrantMarker)
                        || MigrateLegacyGrantMarker(player, MutantGrantMarker, mutantGrant: true))
                    {
                        message = "This character has already received the Mutant hybrid cybernetics grant.";
                        return false;
                    }
                    int before = player.GetIntProperty("CyberneticsLicenses");
                    int amount = Math.Max(0, 2 - before);
                    try
                    {
                        // The marker and resource now live on the same vanilla
                        // serialized player object. A later game save persists
                        // them together; no external write can split the grant.
                        player.SetIntProperty(MutantGrantMarker, 1);
                        if (amount > 0)
                        {
                            player.ModIntProperty("CyberneticsLicenses", amount);
                        }
                    }
                    catch (Exception exception)
                    {
                        player.RemoveIntProperty(MutantGrantMarker);
                        QudTweakerLog.WarnOnce(
                            "hybrid-mutant-grant",
                            "The Mutant hybrid grant failed before it could be committed.",
                            exception);
                        message = "The Mutant hybrid grant failed safely and may be retried.";
                        return false;
                    }
                    message = amount > 0
                        ? "Granted " + amount + " cybernetics license point(s), bringing the hybrid baseline to 2."
                        : "The character already has at least the 2-point hybrid cybernetics baseline; the grant is now recorded.";
                    return true;
                }

                if (player.IsTrueKin())
                {
                    if (HasGrantMarker(player, TrueKinGrantMarker)
                        || MigrateLegacyGrantMarker(player, TrueKinGrantMarker, mutantGrant: false))
                    {
                        message = "This character has already received the True Kin hybrid mutation-point grant.";
                        return false;
                    }
                    player.RequirePart<Mutations>();
                    int before = player.Stat("MP");
                    int amount = Math.Max(0, 12 - before);
                    try
                    {
                        player.SetIntProperty(TrueKinGrantMarker, 1);
                        if (amount > 0 && !player.GainMP(amount))
                        {
                            player.RemoveIntProperty(TrueKinGrantMarker);
                            message = "The character could not receive mutation points; the one-time marker was not consumed.";
                            return false;
                        }
                    }
                    catch (Exception exception)
                    {
                        player.RemoveIntProperty(TrueKinGrantMarker);
                        QudTweakerLog.WarnOnce(
                            "hybrid-truekin-grant",
                            "The True Kin hybrid grant failed before it could be committed.",
                            exception);
                        message = "The True Kin hybrid grant failed safely and may be retried.";
                        return false;
                    }
                    message = amount > 0
                        ? "Granted " + amount + " mutation point(s), bringing the hybrid baseline to 12."
                        : "The character already has at least the 12-point hybrid mutation baseline; the grant is now recorded.";
                    return true;
                }

                message = "The current body is neither the original Mutated Human nor True Kin genotype.";
                return false;
            }
        }

        private static bool HasGrantMarker(GameObject player, string marker)
        {
            return player.GetIntProperty(marker) > 0;
        }

        private static bool MigrateLegacyGrantMarker(
            GameObject player,
            string marker,
            bool mutantGrant)
        {
            string gameId;
            try
            {
                gameId = The.Game?.GameID;
            }
            catch
            {
                gameId = null;
            }
            if (string.IsNullOrWhiteSpace(gameId)
                || !File.Exists(QudTweakerPaths.HybridGrantStateFile))
            {
                return false;
            }

            HybridGrantStateFile state = LoadState();
            if (!state.Games.TryGetValue(gameId, out HybridGrantRecord record)
                || record == null
                || !(mutantGrant ? record.MutantLicenseGranted : record.TrueKinMutationPointsGranted))
            {
                return false;
            }

            player.SetIntProperty(marker, 1);
            QudTweakerLog.Info("Migrated a legacy external hybrid grant record onto the vanilla player object.");
            return true;
        }

        private static HybridGrantStateFile LoadState()
        {
            try
            {
                QudTweakerPaths.EnsureDirectories();
                if (!File.Exists(QudTweakerPaths.HybridGrantStateFile))
                {
                    return new HybridGrantStateFile();
                }
                HybridGrantStateFile state = JsonConvert.DeserializeObject<HybridGrantStateFile>(
                    File.ReadAllText(QudTweakerPaths.HybridGrantStateFile));
                if (state == null || state.SchemaVersion != 1 || state.Games == null)
                {
                    throw new InvalidDataException("Unsupported or empty hybrid grant state.");
                }
                return state;
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "hybrid-grant-state-read",
                    "The legacy hybrid grant state could not be read; no marker was migrated from that file.",
                    exception);
                return new HybridGrantStateFile();
            }
        }
    }
}
