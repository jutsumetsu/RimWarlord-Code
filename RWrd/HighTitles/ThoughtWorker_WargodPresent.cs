using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HighTitles
{
    public class ThoughtWorker_WargodPresent : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p == null || p.MapHeld == null || p.Faction == null)
            {
                return ThoughtState.Inactive;
            }
            if (HighTitleUtility.IsWargod(p))
            {
                return ThoughtState.Inactive;
            }
            bool present = false;
            foreach (Pawn pawn in p.MapHeld.mapPawns.AllPawnsSpawned)
            {
                if (pawn != p && pawn.Faction == p.Faction && HighTitleUtility.IsWargod(pawn))
                {
                    present = true;
                    break;
                }
            }
            if (!present)
            {
                return ThoughtState.Inactive;
            }
            if (p.Ideo != null)
            {
                PreceptDef honorable = DefDatabase<PreceptDef>.GetNamedSilentFail("EMPower_Honorable");
                if (honorable != null && p.Ideo.HasPrecept(honorable))
                {
                    return ThoughtState.ActiveAtStage(1);
                }
                PreceptDef horrible = DefDatabase<PreceptDef>.GetNamedSilentFail("EMPower_Horrible");
                if (horrible != null && p.Ideo.HasPrecept(horrible))
                {
                    return ThoughtState.ActiveAtStage(2);
                }
            }
            return ThoughtState.ActiveDefault;
        }
    }
}
