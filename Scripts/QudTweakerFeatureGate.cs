using XRL.World;

namespace QudTweaker
{
    internal static class QudTweakerFeatureGate
    {
        public static bool CanRun(bool featureEnabled)
        {
            return QudTweakerOptions.OptionsReady
                && QudTweakerOptions.MasterEnabled
                && featureEnabled;
        }

        public static bool CanRunForPlayer(bool featureEnabled, GameObject actor)
        {
            if (!CanRun(featureEnabled) || actor == null)
            {
                return false;
            }
            try
            {
                return actor.IsPlayer();
            }
            catch
            {
                return false;
            }
        }
    }
}
