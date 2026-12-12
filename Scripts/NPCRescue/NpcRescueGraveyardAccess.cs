using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using XRL.World;

namespace QudTweaker
{
    /// <summary>
    /// Graveyard.Objects is a public field up to 2.0.211 and non-public from 2.0.213
    /// (Diaspora). It is the same RingDeque&lt;GameObject&gt; in both, which implements
    /// ICollection&lt;GameObject&gt;, so it is read through reflection here.
    /// </summary>
    internal static class NpcRescueGraveyardAccess
    {
        internal static readonly FieldInfo ObjectsField = AccessTools.Field(typeof(Graveyard), "Objects");

        internal static ICollection<GameObject> Objects(Graveyard graveyard)
        {
            if (graveyard == null || ObjectsField == null)
            {
                return null;
            }
            return ObjectsField.GetValue(graveyard) as ICollection<GameObject>;
        }
    }
}
