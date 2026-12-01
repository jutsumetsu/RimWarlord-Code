using Electromagnetic.Core;
using Electromagnetic.GameComponents;
using Electromagnetic.ModExtension;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HighTitles
{
    public static class WargodThresholdUtility
    {
        public static int WargodThreshold
        {
            get
            {
                if (Current.Game.GetComponent<GameComponent_ElectromagneticEnvironment>().stage > EnvironmentStage.Classic)
                {
                    return 21;
                }
                return 12;
            }
        }

        public static bool Meets(Pawn pawn)
        {
            if (pawn == null)
            {
                return false;
            }
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null)
            {
                return false;
            }
            return root.energy.AvailableLevel >= WargodThreshold;
        }
    }
}
