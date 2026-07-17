using System;
using System.Reflection;
using HarmonyLib;
using XRL.World;
using XRL.World.Parts;

namespace QudTweaker
{
    internal static class NpcRescueRuntime
    {
        internal static readonly FieldInfo DyingField = AccessTools.Field(
            typeof(GameObject),
            "Dying");

        internal static readonly FieldInfo GameUniqueTriggeredField = AccessTools.Field(
            typeof(GameUnique),
            "Triggered");

        internal static readonly FieldInfo ZoneGraveyardField = AccessTools.Field(
            typeof(Zone),
            "_Graveyard");

        public static bool TryReadDying(GameObject obj, out bool dying)
        {
            dying = false;
            if (obj == null || DyingField == null)
            {
                return false;
            }

            object value = DyingField.GetValue(obj);
            if (!(value is bool))
            {
                return false;
            }
            dying = (bool)value;
            return true;
        }

        public static void ClearDying(GameObject obj)
        {
            if (obj != null && DyingField != null)
            {
                DyingField.SetValue(obj, false);
            }
        }

        public static bool TrySetGameUniqueTriggered(GameUnique unique, bool value)
        {
            if (unique == null)
            {
                return true;
            }
            if (GameUniqueTriggeredField == null)
            {
                return false;
            }
            GameUniqueTriggeredField.SetValue(unique, value);
            return true;
        }

        public static bool TryGetGameUniqueTriggered(GameUnique unique, out bool value)
        {
            value = false;
            if (unique == null)
            {
                return true;
            }
            if (GameUniqueTriggeredField == null)
            {
                return false;
            }

            object raw = GameUniqueTriggeredField.GetValue(unique);
            if (!(raw is bool))
            {
                return false;
            }
            value = (bool)raw;
            return true;
        }

        public static Graveyard GetExistingGraveyard(Zone zone)
        {
            if (zone == null || ZoneGraveyardField == null)
            {
                return null;
            }
            return ZoneGraveyardField.GetValue(zone) as Graveyard;
        }

        public static bool IsValid(GameObject obj)
        {
            try
            {
                return GameObject.Validate(obj);
            }
            catch
            {
                return obj != null;
            }
        }

        public static string DisplayName(GameObject obj)
        {
            try
            {
                return string.IsNullOrEmpty(obj?.DisplayName)
                    ? "<unnamed NPC>"
                    : obj.DisplayName;
            }
            catch
            {
                return "<unreadable NPC>";
            }
        }

        public static string ObjectId(GameObject obj)
        {
            try
            {
                return obj?.ID ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static string Blueprint(GameObject obj)
        {
            try
            {
                return obj?.Blueprint ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static string DescribeLocation(GameObject obj)
        {
            try
            {
                return DescribeCell(obj?.CurrentCell);
            }
            catch
            {
                return "location unavailable";
            }
        }

        public static string DescribeCell(Cell cell)
        {
            if (cell == null)
            {
                return "detached from the map";
            }

            Zone zone = cell.ParentZone;
            string zoneName = null;
            string zoneId = null;
            try
            {
                zoneName = zone?.DisplayName;
                zoneId = zone?.ZoneID;
            }
            catch
            {
            }

            string label = !string.IsNullOrEmpty(zoneName)
                ? zoneName
                : (!string.IsNullOrEmpty(zoneId) ? zoneId : "unknown zone");
            return label + " at " + cell.X + "," + cell.Y;
        }

        public static string DescribeZone(Zone zone)
        {
            if (zone == null)
            {
                return "unknown graveyard";
            }
            try
            {
                if (!string.IsNullOrEmpty(zone.DisplayName))
                {
                    return zone.DisplayName;
                }
                if (!string.IsNullOrEmpty(zone.ZoneID))
                {
                    return zone.ZoneID;
                }
            }
            catch
            {
            }
            return "unknown graveyard";
        }

        public static bool HasDelimitedToken(string value, string token)
        {
            if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(token))
            {
                return false;
            }

            string[] parts = value.Split(',');
            for (int index = 0; index < parts.Length; index++)
            {
                if (string.Equals(parts[index].Trim(), token, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool ContainsIgnoreCase(string value, string query)
        {
            return string.IsNullOrEmpty(query)
                || (!string.IsNullOrEmpty(value)
                    && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
