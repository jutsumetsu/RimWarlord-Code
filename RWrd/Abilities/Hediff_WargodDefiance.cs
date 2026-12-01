using Electromagnetic.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Abilities
{
    public class Hediff_WargodDefiance : HediffWithComps
    {
        public override void PostTick()
        {
            base.PostTick();
            if (this.pawn == null || this.pawn.Dead) return;
            if (Find.TickManager.TicksGame % WargodDeathUtility.DefianceInterval != 0) return;
            WargodDeathUtility.TickDefiance(this.pawn);
        }
    }
}
