using System;
using XRL;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    internal static class NpcRescueEligibility
    {
        private const int PartyChainLimit = 16;

        public static bool IsAutomaticCandidate(GameObject obj)
        {
            try
            {
                if (!IsRealNpc(obj))
                {
                    return false;
                }

                if (IsPlayerLed(obj))
                {
                    return true;
                }

                // QuestGiver is already a narrow, gameplay-critical signal.
                // Some fixed quest NPCs intentionally use a role name instead
                // of proper-name grammar, so do not exclude them here.
                if (obj.HasPropertyOrTag("QuestGiver"))
                {
                    return true;
                }

                if (!obj.HasProperName)
                {
                    return false;
                }
                if (obj.GetPart<GenericInventoryRestocker>() != null)
                {
                    return true;
                }

                GameObjectBlueprint blueprint = GetBlueprint(obj.Blueprint);
                return obj.GetPart<ConversationScript>() != null
                    && blueprint != null
                    && blueprint.HasTagOrProperty("ExcludeFromDynamicEncounters");
            }
            catch (Exception exception)
            {
                QudTweakerLog.WarnOnce(
                    "npc-rescue-eligibility",
                    "NPC Rescue could not classify an object and left its death unchanged.",
                    exception);
                return false;
            }
        }

        public static bool IsBrowsableLivingNpc(GameObject obj)
        {
            try
            {
                return IsRealNpc(obj)
                    && (obj.HasProperName
                        || IsPlayerLed(obj)
                        || obj.HasPropertyOrTag("QuestGiver"));
            }
            catch
            {
                return false;
            }
        }

        public static bool IsBrowsableGraveyardNpc(GameObject obj)
        {
            try
            {
                return IsRealNpc(obj)
                    && (obj.HasProperName
                        || IsPlayerLed(obj)
                        || obj.HasPropertyOrTag("QuestGiver"));
            }
            catch
            {
                return false;
            }
        }

        public static bool IsFixedNpcBlueprint(GameObjectBlueprint blueprint)
        {
            try
            {
                if (blueprint == null
                    || !blueprint.HasPart("Brain")
                    || !blueprint.HasProperName())
                {
                    return false;
                }

                return blueprint.HasTagOrProperty("QuestGiver")
                    || blueprint.HasPart("GenericInventoryRestocker")
                    || (blueprint.HasPart("ConversationScript")
                        && blueprint.HasTagOrProperty("ExcludeFromDynamicEncounters"));
            }
            catch
            {
                return false;
            }
        }

        public static GameObjectBlueprint GetBlueprint(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            try
            {
                return GameObjectFactory.Factory?.GetBlueprintIfExists(name);
            }
            catch
            {
                return null;
            }
        }

        public static bool IsPlayerLed(GameObject obj)
        {
            if (obj == null)
            {
                return false;
            }

            try
            {
                if (obj.Brain?.IsPlayerLed() == true)
                {
                    return true;
                }
            }
            catch
            {
                // Fall through to the bounded, cycle-safe chain walk below.
            }

            GameObject current = obj;
            for (int depth = 0; depth < PartyChainLimit; depth++)
            {
                Brain brain = current.Brain;
                GameObject leader = brain?.PartyLeader;
                if (leader == null || ReferenceEquals(leader, current))
                {
                    return false;
                }
                if (ReferenceEquals(leader, The.Player) || leader.IsPlayer())
                {
                    return true;
                }
                current = leader;
            }
            return false;
        }

        private static bool IsRealNpc(GameObject obj)
        {
            if (obj == null
                || obj.Brain == null
                || obj.Physics == null
                || obj.IsTemporary
                || ReferenceEquals(obj, The.Player)
                || obj.IsPlayer())
            {
                return false;
            }

            return !obj.HasTagOrProperty("FugueCopy")
                && !obj.HasTagOrProperty("Replica")
                && !obj.HasTagOrProperty("Temporary");
        }
    }
}
