using System;
using System.Collections.Generic;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;
using XRL.World.Skills;

namespace QudTweaker
{
    internal sealed class ActiveSkillProviderSnapshot
    {
        private readonly Dictionary<string, List<string>> _sources =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);

        public readonly List<string> Warnings = new List<string>();

        public IEnumerable<string> ProtectedClasses => _sources.Keys;

        public bool Protects(string className)
        {
            return !string.IsNullOrEmpty(className) && _sources.ContainsKey(className);
        }

        public string Describe(string className)
        {
            List<string> sources;
            return className != null && _sources.TryGetValue(className, out sources)
                ? string.Join(", ", sources.ToArray())
                : string.Empty;
        }

        public void Add(string className, string source)
        {
            if (string.IsNullOrWhiteSpace(className))
            {
                return;
            }

            className = className.Trim();
            source = string.IsNullOrWhiteSpace(source)
                ? "current external provider"
                : source.Trim();

            List<string> sources;
            if (!_sources.TryGetValue(className, out sources))
            {
                sources = new List<string>();
                _sources.Add(className, sources);
            }
            if (!sources.Contains(source))
            {
                sources.Add(source);
            }
        }

        public void Warn(string message, Exception exception = null)
        {
            string detail = message ?? "An external skill provider could not be inspected.";
            if (exception != null && !string.IsNullOrEmpty(exception.Message))
            {
                detail += " " + exception.Message;
            }
            Warnings.Add(detail);
            QudTweakerLog.Warn("Safe Respec provider scan: " + detail);
        }
    }

    internal static class ActiveSkillProviderScanner
    {
        private const string RebukeRobotClass = "Persuasion_RebukeRobot";

        public static ActiveSkillProviderSnapshot Scan(
            GameObject player,
            IEnumerable<string> knownClasses)
        {
            ActiveSkillProviderSnapshot snapshot = new ActiveSkillProviderSnapshot();
            if (player == null)
            {
                snapshot.Warn("No player was available for the current-provider scan.");
                return snapshot;
            }

            ScanEquippedObjectsAndCybernetics(player, snapshot);
            ScanCookingEffects(player, snapshot);
            ScanRuntimeTrackingProperties(player, knownClasses, snapshot);
            return snapshot;
        }

        private static void ScanCookingEffects(
            GameObject player,
            ActiveSkillProviderSnapshot snapshot)
        {
            try
            {
                foreach (ProceduralCookingEffect effect
                    in player.YieldEffects<ProceduralCookingEffect>())
                {
                    if (effect?.units == null)
                    {
                        continue;
                    }

                    for (int index = 0; index < effect.units.Count; index++)
                    {
                        Type skillType = GetCookingSkillType(effect.units[index]);
                        if (skillType != null)
                        {
                            snapshot.Add(
                                skillType.Name,
                                "active cooking skill effect");
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                snapshot.Warn("Active cooking skill effects could not be fully inspected.", exception);
            }
        }

        private static Type GetCookingSkillType(ProceduralCookingEffectUnit unit)
        {
            Type type = unit?.GetType();
            while (type != null && type != typeof(object))
            {
                if (type.IsGenericType
                    && type.GetGenericTypeDefinition()
                        == typeof(ProceduralCookingEffectUnitSkill<>))
                {
                    Type[] arguments = type.GetGenericArguments();
                    return arguments.Length == 1 ? arguments[0] : null;
                }
                type = type.BaseType;
            }
            return null;
        }

        private static void ScanEquippedObjectsAndCybernetics(
            GameObject player,
            ActiveSkillProviderSnapshot snapshot)
        {
            List<GameObject> objects;
            try
            {
                objects = player.GetEquippedObjectsAndInstalledCybernetics();
            }
            catch (Exception exception)
            {
                snapshot.Warn(
                    "Equipped objects and installed cybernetics could not be enumerated.",
                    exception);
                return;
            }

            if (objects == null)
            {
                return;
            }

            HashSet<GameObject> seen = new HashSet<GameObject>();
            for (int index = 0; index < objects.Count; index++)
            {
                GameObject item = objects[index];
                if (item == null || !seen.Add(item))
                {
                    continue;
                }

                try
                {
                    ScanSkillOnEquip(item, snapshot);
                    ScanSingleSkillsoft(item, snapshot);
                    ScanTreeSkillsoft(item, snapshot);
                    ScanCommunicationsInterlock(item, snapshot);
                }
                catch (Exception exception)
                {
                    snapshot.Warn(
                        "A current provider could not be fully inspected: " + SafeName(item) + ".",
                        exception);
                }
            }
        }

        private static void ScanSkillOnEquip(
            GameObject item,
            ActiveSkillProviderSnapshot snapshot)
        {
            SkillOnEquip provider = item.GetPart<SkillOnEquip>();
            if (provider != null && !string.IsNullOrWhiteSpace(provider.ClassName))
            {
                // Protect every currently equipped SkillOnEquip class, including
                // overlap cases where AddedID is zero because the actor already
                // owned the skill when the item was equipped.
                snapshot.Add(
                    provider.ClassName,
                    "equipment: " + SafeName(item));
            }
        }

        private static void ScanSingleSkillsoft(
            GameObject item,
            ActiveSkillProviderSnapshot snapshot)
        {
            CyberneticsSingleSkillsoft provider =
                item.GetPart<CyberneticsSingleSkillsoft>();
            if (provider != null && !string.IsNullOrWhiteSpace(provider.Skill))
            {
                // Protect the configured class even when Applied is false. In
                // that case the skill existed before implantation and the chip
                // may not automatically re-add it after a respec.
                snapshot.Add(
                    provider.Skill,
                    "single skillsoft: " + SafeName(item));
            }
        }

        private static void ScanTreeSkillsoft(
            GameObject item,
            ActiveSkillProviderSnapshot snapshot)
        {
            CyberneticsTreeSkillsoft provider =
                item.GetPart<CyberneticsTreeSkillsoft>();
            if (provider == null || string.IsNullOrWhiteSpace(provider.Skill))
            {
                return;
            }

            string label = "tree skillsoft: " + SafeName(item);
            SkillEntry tree;
            SkillFactory factory = SkillFactory.Factory;
            if (factory != null
                && factory.SkillByClass != null
                && factory.SkillByClass.TryGetValue(provider.Skill, out tree)
                && tree?.PowerList != null)
            {
                for (int index = 0; index < tree.PowerList.Count; index++)
                {
                    string className = tree.PowerList[index]?.Class;
                    if (!string.IsNullOrWhiteSpace(className))
                    {
                        snapshot.Add(className, label);
                    }
                }
                return;
            }

            // PowersAdded is only a fallback: vanilla records powers that this
            // specific chip added, but omits powers the player already owned.
            // The factory path above is therefore preferred for overlap safety.
            if (!string.IsNullOrWhiteSpace(provider.PowersAdded))
            {
                string[] classes = provider.PowersAdded.Split(',');
                for (int index = 0; index < classes.Length; index++)
                {
                    snapshot.Add(classes[index], label);
                }
            }
            snapshot.Warn(
                "The installed tree skillsoft could not resolve its complete skill tree: "
                + provider.Skill + ".");
        }

        private static void ScanCommunicationsInterlock(
            GameObject item,
            ActiveSkillProviderSnapshot snapshot)
        {
            if (item.GetPart<CyberneticsCommunicationsInterlock>() != null)
            {
                snapshot.Add(
                    RebukeRobotClass,
                    "communications interlock: " + SafeName(item));
            }
        }

        private static void ScanRuntimeTrackingProperties(
            GameObject player,
            IEnumerable<string> knownClasses,
            ActiveSkillProviderSnapshot snapshot)
        {
            if (knownClasses == null)
            {
                return;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string rawClassName in knownClasses)
            {
                if (string.IsNullOrWhiteSpace(rawClassName))
                {
                    continue;
                }

                string className = rawClassName.Trim();
                if (!seen.Add(className))
                {
                    continue;
                }

                try
                {
                    if (player.GetIntProperty(className + "Skillsofts", 0) > 0)
                    {
                        snapshot.Add(className, "active skillsoft tracking field");
                    }
                    if (player.GetIntProperty("Equipped" + className, 0) > 0)
                    {
                        snapshot.Add(className, "active cooking/temporary skill effect");
                    }
                }
                catch (Exception exception)
                {
                    snapshot.Warn(
                        "Runtime provider properties could not be read for " + className + ".",
                        exception);
                }
            }
        }

        private static string SafeName(GameObject item)
        {
            try
            {
                return item?.DisplayNameOnlyStripped
                    ?? item?.Blueprint
                    ?? "unnamed object";
            }
            catch
            {
                return item?.Blueprint ?? "unnamed object";
            }
        }
    }
}
