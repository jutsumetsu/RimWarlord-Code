using Electromagnetic.HighTitles;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Core
{
    public class ThoughtWorker_Precept_WargodPassing : ThoughtWorker_Precept
    {
        protected override ThoughtState ShouldHaveThought(Pawn p)
        {
            if (!ModsConfig.IdeologyActive || p == null || p.MapHeld == null)
            {
                return ThoughtState.Inactive;
            }
            if (HighTitleUtility.IsWargod(p))
            {
                return ThoughtState.Inactive;
            }
            foreach (Pawn pawn in p.MapHeld.mapPawns.AllPawnsSpawned)
            {
                if (p != pawn && pawn.Faction != null && p.Faction != null
                    && p.Faction != pawn.Faction && HighTitleUtility.IsWargod(pawn))
                {
                    return ThoughtState.ActiveDefault;
                }
            }
            return ThoughtState.Inactive;
        }
    }
}
