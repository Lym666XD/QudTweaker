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

    [HarmonyPatch]
    internal static class HybridTrueKinLevelMutationPointPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(GetLevelUpPointsEvent),
                nameof(GetLevelUpPointsEvent.GetFor),
                new Type[]
                {
                    typeof(GameObject),
                    typeof(int),
                    typeof(int).MakeByRefType(),
                    typeof(int).MakeByRefType(),
                    typeof(int).MakeByRefType(),
                    typeof(int).MakeByRefType(),
                    typeof(int).MakeByRefType(),
                    typeof(int).MakeByRefType()
                });
        }

        [HarmonyPostfix]
        private static void Postfix(GameObject Actor, ref int MutationPoints)
        {
            try
            {
                if (Actor != null
                    && Actor.IsOriginalPlayerBody()
                    && Actor.IsTrueKin()
                    && !Actor.IsMutant()
                    && QudTweakerFeatureGate.CanRun(QudTweakerOptions.HybridEnabled))
                {
                    MutationPoints += 1;
                }
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "hybrid-level-mp",
                    "True Kin level-up mutation-point support failed open.",
                    exception);
            }
        }
    }

    internal sealed class HybridGrantRecord
    {
        public bool MutantLicenseGranted;
        public bool TrueKinMutationPointsGranted;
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

            string gameId;
            try
            {
                gameId = The.Game?.GameID;
            }
            catch
            {
                gameId = null;
            }
            if (string.IsNullOrWhiteSpace(gameId))
            {
                message = "This save does not yet have a stable GameID; save once and try again.";
                return false;
            }

            lock (Sync)
            {
                HybridGrantStateFile state = LoadState();
                HybridGrantRecord record;
                if (!state.Games.TryGetValue(gameId, out record) || record == null)
                {
                    record = new HybridGrantRecord();
                    state.Games[gameId] = record;
                }

                if (player.IsMutant())
                {
                    if (record.MutantLicenseGranted)
                    {
                        message = "This save has already received the Mutant hybrid cybernetics grant.";
                        return false;
                    }
                    int before = player.GetIntProperty("CyberneticsLicenses");
                    int amount = Math.Max(0, 2 - before);
                    if (amount > 0)
                    {
                        player.ModIntProperty("CyberneticsLicenses", amount);
                    }
                    record.MutantLicenseGranted = true;
                    SaveState(state);
                    message = amount > 0
                        ? "Granted " + amount + " cybernetics license point(s), bringing the hybrid baseline to 2."
                        : "The character already has at least the 2-point hybrid cybernetics baseline; the grant is now recorded.";
                    return true;
                }

                if (player.IsTrueKin())
                {
                    if (record.TrueKinMutationPointsGranted)
                    {
                        message = "This save has already received the True Kin hybrid mutation-point grant.";
                        return false;
                    }
                    player.RequirePart<Mutations>();
                    int before = player.Stat("MP");
                    int amount = Math.Max(0, 12 - before);
                    if (amount > 0)
                    {
                        player.GainMP(amount);
                    }
                    record.TrueKinMutationPointsGranted = true;
                    SaveState(state);
                    message = amount > 0
                        ? "Granted " + amount + " mutation point(s), bringing the hybrid baseline to 12."
                        : "The character already has at least the 12-point hybrid mutation baseline; the grant is now recorded.";
                    return true;
                }

                message = "The current body is neither the original Mutated Human nor True Kin genotype.";
                return false;
            }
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
                    "Hybrid grant state could not be read; no grant was recorded from that file.",
                    exception);
                return new HybridGrantStateFile();
            }
        }

        private static void SaveState(HybridGrantStateFile state)
        {
            QudTweakerPaths.EnsureDirectories();
            string json = JsonConvert.SerializeObject(state, Formatting.Indented) + Environment.NewLine;
            File.WriteAllText(QudTweakerPaths.HybridGrantStateFile, json);
        }
    }
}
