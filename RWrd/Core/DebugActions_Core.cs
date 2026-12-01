using LudeonTK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Core
{
    public static class DebugActions_Core
    {
        [DebugAction("Electromagnetic", "Wargod: force kill selected",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ForceKillSelected(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return;
            WargodDeathUtility.ForceKill(pawn, null);
        }

        [DebugAction("Electromagnetic", "Wargod: force destroy selected",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void ForceDestroySelected(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed) return;
            WargodDeathUtility.ForceDestroy(pawn);
        }
    }
}
