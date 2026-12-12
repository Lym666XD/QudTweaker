using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Qud.UI;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.UI.Framework;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Capabilities;
using XRL.World.Parts;
using XRL.World.Parts.Mutation;
using XRL.World.Skills;
using XRL.World.Tinkering;

namespace QudTweaker
{
    internal static class QudTweakerCompatibility
    {
        public static void RunStartupCheck()
        {
            List<string> missing = new List<string>();

            Require(missing, "XRLCore.XPMul.get", AccessTools.PropertyGetter(typeof(XRLCore), nameof(XRLCore.XPMul)));
            Require(missing, "Experience.HandleEvent(AwardXPEvent)", AccessTools.Method(typeof(Experience), nameof(Experience.HandleEvent), new Type[] { typeof(AwardXPEvent) }));
            Require(missing, "GameObject.GetMaxCarriedWeight", AccessTools.Method(typeof(GameObject), nameof(GameObject.GetMaxCarriedWeight), new Type[0]));
            Require(missing, "ItemModding.ModKey", AccessTools.Method(typeof(ItemModding), nameof(ItemModding.ModKey), new Type[] { typeof(GameObject) }));
            Require(missing, "ItemModding.ModAppropriate", AccessTools.Method(
                typeof(ItemModding),
                nameof(ItemModding.ModAppropriate),
                new Type[] { typeof(GameObject), typeof(TinkerData), typeof(string) }));
            Require(missing, "ItemModding.ModificationApplicable", AccessTools.Method(
                typeof(ItemModding),
                nameof(ItemModding.ModificationApplicable),
                new Type[] { typeof(string), typeof(GameObject), typeof(GameObject), typeof(string) }));
            Require(missing, "TinkerData.CanMod", AccessTools.Method(
                typeof(TinkerData),
                nameof(TinkerData.CanMod),
                new Type[] { typeof(string) }));
            Require(missing, "TinkeringStatusScreen.UpdateViewFromData", AccessTools.Method(
                typeof(TinkeringStatusScreen),
                nameof(TinkeringStatusScreen.UpdateViewFromData),
                new Type[0]));
            Require(missing, "TinkeringLine.setData", AccessTools.Method(
                typeof(TinkeringLine),
                nameof(TinkeringLine.setData),
                new Type[] { typeof(FrameworkDataElement) }));
            RequireField(missing, "TinkeringLine.text", AccessTools.Field(
                typeof(TinkeringLine),
                "text"));
            Require(missing, "ModificationFactory.ModsByPart.get", AccessTools.PropertyGetter(
                typeof(ModificationFactory),
                nameof(ModificationFactory.ModsByPart)));
            Require(missing, "TinkeringScreen.PerformUITinkerMod", AccessTools.Method(
                typeof(TinkeringScreen),
                nameof(TinkeringScreen.PerformUITinkerMod),
                new Type[]
                {
                    typeof(GameObject), typeof(GameObject), typeof(TinkerData), typeof(BitCost),
                    typeof(IEvent), typeof(bool).MakeByRefType(), typeof(List<GameObject>)
                }));
            Require(missing, "GameObject.EquipFromPopulationTable", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.EquipFromPopulationTable),
                new Type[] { typeof(string), typeof(int), typeof(Action<GameObject>), typeof(string), typeof(bool), typeof(bool) }));
            Require(missing, "GenericInventoryRestocker.TurnTick", AccessTools.Method(
                typeof(GenericInventoryRestocker),
                nameof(GenericInventoryRestocker.TurnTick),
                new Type[] { typeof(long), typeof(int) }));
            Require(missing, "GenericInventoryRestocker.PerformStock", AccessTools.Method(
                typeof(GenericInventoryRestocker),
                nameof(GenericInventoryRestocker.PerformStock),
                new Type[] { typeof(bool), typeof(bool) }));
            Require(missing, "GameObject.GetBlueprint", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.GetBlueprint),
                new Type[] { typeof(bool) }));
            Require(missing, "GameObjectBlueprint.InheritsFrom", AccessTools.Method(
                typeof(GameObjectBlueprint),
                nameof(GameObjectBlueprint.InheritsFrom),
                new Type[] { typeof(string) }));
            Require(missing, "GameObject.IsHero", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.IsHero),
                new Type[0]));
            Require(missing, "GameObject.HasProperName.get", AccessTools.PropertyGetter(
                typeof(GameObject),
                nameof(GameObject.HasProperName)));
            RequireField(missing, "GenericInventoryRestocker.RestockFrequency", AccessTools.Field(
                typeof(GenericInventoryRestocker),
                nameof(GenericInventoryRestocker.RestockFrequency)));
            Require(missing, "GlobalConfig.GetBoolSetting", AccessTools.Method(
                typeof(GlobalConfig),
                nameof(GlobalConfig.GetBoolSetting),
                new Type[] { typeof(string), typeof(bool) }));
            Require(missing, "GetTinkeringBonusEvent.GetFor(disassembly overload)", AccessTools.Method(
                typeof(GetTinkeringBonusEvent),
                nameof(GetTinkeringBonusEvent.GetFor),
                new Type[]
                {
                    typeof(GameObject), typeof(GameObject), typeof(string), typeof(int), typeof(int),
                    typeof(bool).MakeByRefType(), typeof(bool), typeof(bool)
                }));
            Require(missing, "AIHelpBroadcastEvent.Send", AccessTools.Method(
                typeof(AIHelpBroadcastEvent),
                nameof(AIHelpBroadcastEvent.Send),
                new Type[] { typeof(GameObject), typeof(GameObject), typeof(GameObject), typeof(string), typeof(int), typeof(float), typeof(HelpCause) }));
            Require(missing, "TakenEvent.Send", AccessTools.Method(
                typeof(TakenEvent),
                nameof(TakenEvent.Send),
                new Type[] { typeof(GameObject), typeof(GameObject), typeof(string) }));
            Require(missing, "EquippedEvent.Send", AccessTools.Method(
                typeof(EquippedEvent),
                nameof(EquippedEvent.Send),
                new Type[] { typeof(GameObject), typeof(GameObject), typeof(BodyPart) }));
            Require(missing, "ITeleporter.AttemptTeleport", AccessTools.Method(
                typeof(ITeleporter),
                nameof(ITeleporter.AttemptTeleport),
                new Type[] { typeof(GameObject), typeof(IEvent) }));
            Require(missing, "Garbage.AttemptRifle", AccessTools.Method(
                typeof(Garbage),
                nameof(Garbage.AttemptRifle),
                new Type[] { typeof(GameObject), typeof(bool), typeof(Cell), typeof(List<GameObject>) }));
            Require(missing, "SapOnPenetration.FireEvent", AccessTools.Method(
                typeof(SapOnPenetration),
                nameof(SapOnPenetration.FireEvent),
                new Type[] { typeof(XRL.World.Event) }));
            Require(missing, "GameObject.GetStat", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.GetStat),
                new Type[] { typeof(string) }));
            Require(missing, "SkillFactory.Factory.get", AccessTools.PropertyGetter(
                typeof(SkillFactory),
                nameof(SkillFactory.Factory)));
            Require(missing, "SkillFactory.TryGetFirstEntry", AccessTools.Method(
                typeof(SkillFactory),
                nameof(SkillFactory.TryGetFirstEntry),
                new Type[] { typeof(string), typeof(IBaseSkillEntry).MakeByRefType() }));
            RequireField(missing, "SkillFactory.EntriesByClass", AccessTools.Field(
                typeof(SkillFactory),
                nameof(SkillFactory.EntriesByClass)));
            RequireField(missing, "SkillFactory.SkillByClass", AccessTools.Field(
                typeof(SkillFactory),
                nameof(SkillFactory.SkillByClass)));
            RequireField(missing, "SkillEntry.PowerList", AccessTools.Field(
                typeof(SkillEntry),
                nameof(SkillEntry.PowerList)));
            Require(missing, "Skills.RemoveSkill", AccessTools.Method(
                typeof(XRL.World.Parts.Skills),
                nameof(XRL.World.Parts.Skills.RemoveSkill),
                new Type[] { typeof(XRL.World.Parts.Skill.BaseSkill) }));
            Require(missing, "GameObject.GetEquippedObjectsAndInstalledCybernetics", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.GetEquippedObjectsAndInstalledCybernetics),
                new Type[0]));
            Require(missing, "GameObject.GetIntProperty", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.GetIntProperty),
                new Type[] { typeof(string), typeof(int) }));
            RequireField(missing, "SapOnPenetration.Stat", AccessTools.Field(
                typeof(SapOnPenetration),
                nameof(SapOnPenetration.Stat)));
            Require(missing, "Statistic.BaseValue.get", AccessTools.PropertyGetter(
                typeof(Statistic),
                nameof(Statistic.BaseValue)));
            Require(missing, "Statistic.BaseValue.set", AccessTools.PropertySetter(
                typeof(Statistic),
                nameof(Statistic.BaseValue)));
            Require(missing, "RandomLoot.HandleEvent(BeforeDeathRemovalEvent)", AccessTools.Method(
                typeof(RandomLoot),
                nameof(RandomLoot.HandleEvent),
                new Type[] { typeof(BeforeDeathRemovalEvent) }));
            Require(missing, "BaseMutation.GetMaxLevel", AccessTools.Method(typeof(BaseMutation), nameof(BaseMutation.GetMaxLevel), new Type[0]));
            Require(missing, "BaseMutation.GetMutationCap", AccessTools.Method(typeof(BaseMutation), nameof(BaseMutation.GetMutationCap), new Type[0]));
            Require(missing, "CharacterStatusScreen.HandleHighlightMutation", AccessTools.Method(
                typeof(CharacterStatusScreen),
                nameof(CharacterStatusScreen.HandleHighlightMutation),
                new Type[] { typeof(FrameworkDataElement) }));
            Require(missing, "CyberneticsTerminal.IsAuthorized", AccessTools.Method(
                typeof(CyberneticsTerminal),
                nameof(CyberneticsTerminal.IsAuthorized),
                new Type[] { typeof(GameObject) }));
            Require(missing, "CyberneticsScreenInstallLocation.OnUpdate", AccessTools.Method(
                typeof(CyberneticsScreenInstallLocation),
                "OnUpdate",
                new Type[0]));
            Require(missing, "CyberneticsScreenInstallLocation.Activate", AccessTools.Method(
                typeof(CyberneticsScreenInstallLocation),
                nameof(CyberneticsScreenInstallLocation.Activate),
                new Type[0]));
            RequireField(missing, "CyberneticsScreenInstallLocation.Implant", AccessTools.Field(
                typeof(CyberneticsScreenInstallLocation),
                "Implant"));
            RequireField(missing, "CyberneticsScreenInstallLocation.Slots", AccessTools.Field(
                typeof(CyberneticsScreenInstallLocation),
                "Slots"));
            Require(missing, "BodyPart.CanReceiveCyberneticImplant", AccessTools.Method(
                typeof(BodyPart),
                nameof(BodyPart.CanReceiveCyberneticImplant),
                new Type[0]));
            Require(missing, "GameObject.IsEquippedProperly(BodyPart)", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.IsEquippedProperly),
                new Type[] { typeof(BodyPart) }));
            Require(missing, "StatusScreen.TreatAsMutant", AccessTools.Method(
                typeof(StatusScreen),
                nameof(StatusScreen.TreatAsMutant),
                new Type[] { typeof(GameObject) }));
            Require(missing, "StatusScreen.BuyRandomMutation", AccessTools.Method(
                typeof(StatusScreen),
                nameof(StatusScreen.BuyRandomMutation),
                new Type[] { typeof(GameObject) }));
            Require(missing, "PsychicHunterSystem.GetNumPsychicHunters", AccessTools.Method(
                typeof(PsychicHunterSystem),
                nameof(PsychicHunterSystem.GetNumPsychicHunters),
                new Type[] { typeof(int) }));
            Require(missing, "GetLevelUpPointsEvent.GetFor", AccessTools.Method(
                typeof(GetLevelUpPointsEvent),
                nameof(GetLevelUpPointsEvent.GetFor),
                new Type[]
                {
                    typeof(GameObject), typeof(int),
                    typeof(int).MakeByRefType(), typeof(int).MakeByRefType(), typeof(int).MakeByRefType(),
                    typeof(int).MakeByRefType(), typeof(int).MakeByRefType(), typeof(int).MakeByRefType()
                }));
            Require(missing, "Body.UpdateBodyParts", AccessTools.Method(typeof(Body), nameof(Body.UpdateBodyParts), new Type[] { typeof(int) }));
            Require(missing, "Body.Rebuild", AccessTools.Method(typeof(Body), nameof(Body.Rebuild), new Type[] { typeof(string) }));
            Require(missing, "GetLevelUpPointsEvent.GetFor", AccessTools.Method(
                typeof(GetLevelUpPointsEvent),
                nameof(GetLevelUpPointsEvent.GetFor),
                new Type[]
                {
                    typeof(GameObject), typeof(int),
                    typeof(int).MakeByRefType(), typeof(int).MakeByRefType(), typeof(int).MakeByRefType(),
                    typeof(int).MakeByRefType(), typeof(int).MakeByRefType(), typeof(int).MakeByRefType()
                }));
            Require(missing, "GetLostChanceEvent.GetFor", AccessTools.Method(
                typeof(GetLostChanceEvent),
                nameof(GetLostChanceEvent.GetFor),
                new Type[] { typeof(GameObject), typeof(string), typeof(int), typeof(int), typeof(bool) }));
            Require(missing, "GameObjectFactory.GetBlueprintsWithTag", AccessTools.Method(
                typeof(GameObjectFactory),
                nameof(GameObjectFactory.GetBlueprintsWithTag),
                new Type[] { typeof(string), typeof(bool) }));
            Require(missing, "Body.RemovePart", AccessTools.Method(typeof(Body), nameof(Body.RemovePart), new Type[] { typeof(BodyPart), typeof(bool) }));
            Require(missing, "BodyPart.Unimplant", AccessTools.Method(typeof(BodyPart), nameof(BodyPart.Unimplant), new Type[] { typeof(bool) }));
            Require(missing, "BodyPart.UnequipPartAndChildren", AccessTools.Method(
                typeof(BodyPart),
                nameof(BodyPart.UnequipPartAndChildren),
                new Type[] { typeof(bool), typeof(IInventory), typeof(bool) }));
            Require(missing, "GameObject.ReceiveObject", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.ReceiveObject),
                new Type[] { typeof(GameObject), typeof(bool), typeof(string) }));
            Require(missing, "Inventory.AddObject", AccessTools.Method(
                typeof(Inventory),
                nameof(Inventory.AddObject),
                new Type[] { typeof(GameObject), typeof(GameObject), typeof(bool), typeof(bool), typeof(bool), typeof(IEvent) }));
            Require(missing, "Brain.GetFeeling", AccessTools.Method(typeof(Brain), nameof(Brain.GetFeeling), new Type[] { typeof(GameObject) }));
            Require(missing, "Brain.IsPlayerLed", AccessTools.Method(typeof(Brain), nameof(Brain.IsPlayerLed), new Type[0]));
            Require(missing, "XRLCore.PlayerTurn", AccessTools.Method(typeof(XRLCore), nameof(XRLCore.PlayerTurn), new Type[0]));
            Require(missing, "BeforeDestroyObjectEvent.Check", AccessTools.Method(
                typeof(BeforeDestroyObjectEvent),
                nameof(BeforeDestroyObjectEvent.Check),
                new Type[]
                {
                    typeof(GameObject), typeof(bool), typeof(bool), typeof(string), typeof(string)
                }));
            Require(missing, "Physics.TeardownForDestroy", AccessTools.Method(
                typeof(Physics),
                nameof(Physics.TeardownForDestroy),
                new Type[] { typeof(bool), typeof(bool) }));
            Require(missing, "GameObject.RestorePristineHealth", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.RestorePristineHealth),
                new Type[] { typeof(bool), typeof(bool) }));
            Require(missing, "GameObject.StopFighting", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.StopFighting),
                new Type[] { typeof(bool) }));
            Require(missing, "GameObject.TeleportTo", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.TeleportTo),
                new Type[]
                {
                    typeof(Cell), typeof(int?), typeof(bool), typeof(bool), typeof(bool),
                    typeof(bool), typeof(string), typeof(string)
                }));
            Require(missing, "GameObject.MakeActive", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.MakeActive),
                new Type[] { typeof(bool) }));
            Require(missing, "GameObject.Pool", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.Pool),
                new Type[0]));
            Require(missing, "GameObject.GetWholeInventory", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.GetWholeInventory),
                new Type[0]));
            Require(missing, "GameObject.GetStringProperty", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.GetStringProperty),
                new Type[] { typeof(string), typeof(string) }));
            Require(missing, "GameObject.ID.set", AccessTools.PropertySetter(
                typeof(GameObject),
                nameof(GameObject.ID)));
            Require(missing, "GameObject.DisplayName.set", AccessTools.PropertySetter(
                typeof(GameObject),
                nameof(GameObject.DisplayName)));
            Require(missing, "GameObject.HasProperName.set", AccessTools.PropertySetter(
                typeof(GameObject),
                nameof(GameObject.HasProperName)));
            Require(missing, "Cell.GetFirstEmptyAdjacentCell", AccessTools.Method(
                typeof(Cell),
                nameof(Cell.GetFirstEmptyAdjacentCell),
                new Type[0]));
            Require(missing, "Cell.AddObject(GameObject)", AccessTools.Method(
                typeof(Cell),
                nameof(Cell.AddObject),
                new Type[]
                {
                    typeof(GameObject), typeof(bool), typeof(bool), typeof(bool), typeof(bool),
                    typeof(bool), typeof(bool), typeof(bool), typeof(string), typeof(string),
                    typeof(GameObject), typeof(GameObject), typeof(GameObject), typeof(GameObject),
                    typeof(List<GameObject>), typeof(IEvent)
                }));
            Require(missing, "Graveyard.Add", AccessTools.Method(
                typeof(Graveyard),
                nameof(Graveyard.Add),
                new Type[] { typeof(GameObject) }));
            Require(missing, "RingDeque<GameObject>.Remove", AccessTools.Method(
                typeof(XRL.Collections.RingDeque<GameObject>),
                nameof(XRL.Collections.RingDeque<GameObject>.Remove),
                new Type[] { typeof(GameObject) }));
            Require(missing, "Zone.GetObjects", AccessTools.Method(
                typeof(Zone),
                nameof(Zone.GetObjects),
                new Type[0]));
            Require(missing, "ZoneManager.FindObjectByID(string)", AccessTools.Method(
                typeof(ZoneManager),
                nameof(ZoneManager.FindObjectByID),
                new Type[] { typeof(string) }));
            Require(missing, "ZoneManager.FindObjects(predicate)", AccessTools.Method(
                typeof(ZoneManager),
                nameof(ZoneManager.FindObjects),
                new Type[] { typeof(Predicate<GameObject>) }));
            Require(missing, "GameObjectFactory.GetBlueprintIfExists", AccessTools.Method(
                typeof(GameObjectFactory),
                nameof(GameObjectFactory.GetBlueprintIfExists),
                new Type[] { typeof(string) }));
            Require(missing, "GameObjectFactory.CreateObject(full)", AccessTools.Method(
                typeof(GameObjectFactory),
                nameof(GameObjectFactory.CreateObject),
                new Type[]
                {
                    typeof(string), typeof(int), typeof(int), typeof(string),
                    typeof(Action<GameObject>), typeof(Action<GameObject>), typeof(string),
                    typeof(List<GameObject>)
                }));
            Require(missing, "GamePartBlueprint.GetParameterString", AccessTools.Method(
                typeof(GamePartBlueprint),
                nameof(GamePartBlueprint.GetParameterString),
                new Type[] { typeof(string), typeof(string) }));
            Require(missing, "GameObjectBlueprint.HasProperName", AccessTools.Method(
                typeof(GameObjectBlueprint),
                nameof(GameObjectBlueprint.HasProperName),
                new Type[0]));
            Require(missing, "GameObjectBlueprint.HasTagOrProperty", AccessTools.Method(
                typeof(GameObjectBlueprint),
                nameof(GameObjectBlueprint.HasTagOrProperty),
                new Type[] { typeof(string) }));
            Require(missing, "XRLGame.HasStringGameState", AccessTools.Method(
                typeof(XRLGame),
                nameof(XRLGame.HasStringGameState),
                new Type[] { typeof(string) }));
            Require(missing, "XRLGame.GetStringGameState", AccessTools.Method(
                typeof(XRLGame),
                nameof(XRLGame.GetStringGameState),
                new Type[] { typeof(string), typeof(string) }));
            Require(missing, "XRLGame.SetStringGameState", AccessTools.Method(
                typeof(XRLGame),
                nameof(XRLGame.SetStringGameState),
                new Type[] { typeof(string), typeof(string) }));
            Require(missing, "XRLGame.RemoveStringGameState", AccessTools.Method(
                typeof(XRLGame),
                nameof(XRLGame.RemoveStringGameState),
                new Type[] { typeof(string) }));
            Require(missing, "XRLGame.RemoveBooleanGameState", AccessTools.Method(
                typeof(XRLGame),
                nameof(XRLGame.RemoveBooleanGameState),
                new Type[] { typeof(string) }));
            Require(missing, "XRLGame.HasBooleanGameState", AccessTools.Method(
                typeof(XRLGame),
                nameof(XRLGame.HasBooleanGameState),
                new Type[] { typeof(string) }));
            Require(missing, "XRLGame.GetBooleanGameState", AccessTools.Method(
                typeof(XRLGame),
                nameof(XRLGame.GetBooleanGameState),
                new Type[] { typeof(string), typeof(bool) }));
            Require(missing, "XRLGame.SetBooleanGameState", AccessTools.Method(
                typeof(XRLGame),
                nameof(XRLGame.SetBooleanGameState),
                new Type[] { typeof(string), typeof(bool) }));
            Require(missing, "Wishing.HandleWish", AccessTools.Method(
                typeof(Wishing),
                nameof(Wishing.HandleWish),
                new Type[] { typeof(GameObject), typeof(string) }));
            RequireField(missing, "GameObject.Dying", AccessTools.Field(
                typeof(GameObject),
                "Dying"));
            RequireField(missing, "GameUnique.Triggered", AccessTools.Field(
                typeof(GameUnique),
                "Triggered"));
            RequireField(missing, "Zone._Graveyard", AccessTools.Field(
                typeof(Zone),
                "_Graveyard"));
            RequireField(missing, "ZoneManager.CachedObjects", AccessTools.Field(
                typeof(ZoneManager),
                nameof(ZoneManager.CachedObjects)));
            RequireField(missing, "ZoneManager.CachedZones", AccessTools.Field(
                typeof(ZoneManager),
                nameof(ZoneManager.CachedZones)));
            RequireField(missing, "Graveyard.Objects", AccessTools.Field(
                typeof(Graveyard),
                nameof(Graveyard.Objects)));
            RequireField(missing, "GameObjectFactory.BlueprintList", AccessTools.Field(
                typeof(GameObjectFactory),
                nameof(GameObjectFactory.BlueprintList)));

            RequirePatch(missing, "patch ItemModding.ModKey", AccessTools.Method(
                typeof(ItemModding),
                nameof(ItemModding.ModKey),
                new Type[] { typeof(GameObject) }),
                typeof(ItemModSlotsPatch));
            RequirePatch(missing, "patch TinkeringStatusScreen.UpdateViewFromData", AccessTools.Method(
                typeof(TinkeringStatusScreen),
                nameof(TinkeringStatusScreen.UpdateViewFromData),
                new Type[0]),
                typeof(UnsafeItemModCollectionContextPatch));
            RequirePatch(missing, "patch TinkerData.CanMod", AccessTools.Method(
                typeof(TinkerData),
                nameof(TinkerData.CanMod),
                new Type[] { typeof(string) }),
                typeof(CrossTypeTinkerDataPatch));
            RequirePatch(missing, "patch ItemModding.ModificationApplicable", AccessTools.Method(
                typeof(ItemModding),
                nameof(ItemModding.ModificationApplicable),
                new Type[] { typeof(string), typeof(GameObject), typeof(GameObject), typeof(string) }),
                typeof(DangerousItemModificationApplicabilityPatch));
            RequirePatch(missing, "patch TinkeringLine.setData", AccessTools.Method(
                typeof(TinkeringLine),
                nameof(TinkeringLine.setData),
                new Type[] { typeof(FrameworkDataElement) }),
                typeof(UnsafeItemModColorPatch));
            RequirePatch(missing, "patch TinkeringScreen.PerformUITinkerMod", AccessTools.Method(
                typeof(TinkeringScreen),
                nameof(TinkeringScreen.PerformUITinkerMod),
                new Type[]
                {
                    typeof(GameObject), typeof(GameObject), typeof(TinkerData), typeof(BitCost),
                    typeof(IEvent), typeof(bool).MakeByRefType(), typeof(List<GameObject>)
                }),
                typeof(DangerousItemModConfirmationPatch));
            RequirePatch(missing, "patch CyberneticsScreenInstallLocation.OnUpdate", AccessTools.Method(
                typeof(CyberneticsScreenInstallLocation),
                "OnUpdate",
                new Type[0]),
                typeof(NonstandardCyberneticsLocationListPatch));
            RequirePatch(missing, "patch CyberneticsScreenInstallLocation.Activate", AccessTools.Method(
                typeof(CyberneticsScreenInstallLocation),
                nameof(CyberneticsScreenInstallLocation.Activate),
                new Type[0]),
                typeof(DangerousCyberneticsLocationConfirmationPatch));
            RequirePatch(missing, "patch GameObject.IsEquippedProperly(BodyPart)", AccessTools.Method(
                typeof(GameObject),
                nameof(GameObject.IsEquippedProperly),
                new Type[] { typeof(BodyPart) }),
                typeof(InstalledNonstandardCyberneticsEffectPatch));
            RequirePatch(missing, "patch BeforeDestroyObjectEvent.Check", AccessTools.Method(
                typeof(BeforeDestroyObjectEvent),
                nameof(BeforeDestroyObjectEvent.Check),
                new Type[]
                {
                    typeof(GameObject), typeof(bool), typeof(bool), typeof(string), typeof(string)
                }),
                typeof(NpcRescueCapturePatch));

            if (missing.Count == 0)
            {
                QudTweakerLog.Info("Compatibility self-check passed for all guarded runtime targets.");
            }
            else
            {
                QudTweakerLog.WarnOnce(
                    "compatibility-targets",
                    "Compatibility self-check could not find " + missing.Count + " target(s): " + string.Join(", ", missing.ToArray()) + ". Affected patches must remain fail-closed.");
            }
        }

        private static void Require(List<string> missing, string name, MethodBase method)
        {
            if (method == null)
            {
                missing.Add(name);
            }
        }

        private static void RequireField(List<string> missing, string name, FieldInfo field)
        {
            if (field == null)
            {
                missing.Add(name);
            }
        }

        private static void RequirePatch(
            List<string> missing,
            string name,
            MethodBase target,
            Type patchContainer)
        {
            if (target == null || patchContainer == null)
            {
                return;
            }

            try
            {
                Patches patches = Harmony.GetPatchInfo(target);
                if (patches == null
                    || (!ContainsPatch(patches.Prefixes, patchContainer)
                        && !ContainsPatch(patches.Postfixes, patchContainer)
                        && !ContainsPatch(patches.Transpilers, patchContainer)
                        && !ContainsPatch(patches.Finalizers, patchContainer)))
                {
                    missing.Add(name);
                }
            }
            catch (Exception exception)
            {
                missing.Add(name + " (inspection failed)");
                QudTweakerLog.WarnOnce(
                    "compatibility-patch-inspection-" + name,
                    "Could not inspect a critical Harmony patch: " + name + ".",
                    exception);
            }
        }

        private static bool ContainsPatch(IEnumerable<Patch> patches, Type patchContainer)
        {
            if (patches == null)
            {
                return false;
            }

            foreach (Patch patch in patches)
            {
                if (patch?.PatchMethod?.DeclaringType == patchContainer)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
