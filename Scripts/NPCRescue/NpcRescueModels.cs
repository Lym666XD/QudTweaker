using XRL.World;

namespace QudTweaker
{
    internal sealed class NpcRescueVaultEntry
    {
        public readonly string Key;
        public readonly GameObject Object;

        public NpcRescueVaultEntry(string key, GameObject obj)
        {
            Key = key;
            Object = obj;
        }
    }

    internal sealed class NpcRescueLivingEntry
    {
        public readonly GameObject Object;
        public readonly string Location;

        public NpcRescueLivingEntry(GameObject obj, string location)
        {
            Object = obj;
            Location = location;
        }
    }

    internal sealed class NpcRescueGraveyardEntry
    {
        public readonly Graveyard Graveyard;
        public readonly GameObject Object;
        public readonly string Location;

        public NpcRescueGraveyardEntry(
            Graveyard graveyard,
            GameObject obj,
            string location)
        {
            Graveyard = graveyard;
            Object = obj;
            Location = location;
        }
    }

    internal sealed class NpcRescueCorpseEntry
    {
        public readonly GameObject Corpse;
        public readonly string SourceId;
        public readonly string SourceBlueprint;
        public readonly string CreatureName;
        public readonly string DeathReason;
        public readonly string Location;
        public readonly bool FixedBlueprint;

        public NpcRescueCorpseEntry(
            GameObject corpse,
            string sourceId,
            string sourceBlueprint,
            string creatureName,
            string deathReason,
            string location,
            bool fixedBlueprint)
        {
            Corpse = corpse;
            SourceId = sourceId;
            SourceBlueprint = sourceBlueprint;
            CreatureName = creatureName;
            DeathReason = deathReason;
            Location = location;
            FixedBlueprint = fixedBlueprint;
        }
    }

    internal sealed class NpcRescueOperationResult
    {
        public readonly bool Success;
        public readonly string Message;

        private NpcRescueOperationResult(bool success, string message)
        {
            Success = success;
            Message = message;
        }

        public static NpcRescueOperationResult Succeeded(string message)
        {
            return new NpcRescueOperationResult(true, message);
        }

        public static NpcRescueOperationResult Failed(string message)
        {
            return new NpcRescueOperationResult(false, message);
        }
    }
}
