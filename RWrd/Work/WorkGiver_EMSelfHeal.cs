using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse.AI;
using Verse;
using Electromagnetic.Core;

namespace Electromagnetic.Work
{
    public class WorkGiver_EMSelfHeal : WorkGiver_TendSelf
    {
        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (pawn != t)
            {
                return false;
            }
            if (!pawn.CanReserve(pawn, 1, -1, null, forced))
            {
                return false;
            }
            if (!pawn.NeedsRWrdSelfHeal())
            {
                return false;
            }
            return pawn.GetRWrdSelfHealAbility() != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            return pawn.TryMakeRWrdSelfHealJob();
        }
    }
}
