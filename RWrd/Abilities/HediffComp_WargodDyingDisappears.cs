using Electromagnetic.Core;
using Electromagnetic.Setting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Abilities
{
    public class HediffCompProperties_WargodDyingDisappears : HediffCompProperties_Disappears
    {
        public HediffCompProperties_WargodDyingDisappears()
        {
            this.compClass = typeof(HediffComp_WargodDyingDisappears);
        }
    }

    public class HediffComp_WargodDyingDisappears : HediffComp_Disappears
    {
        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (!RWrdSettings.EnableWargodDeathSystem)
            {
                this.Pawn.health.RemoveHediff(this.parent);
                return;
            }
            if (this.ticksToDisappear <= 0 && this.Pawn != null && !this.Pawn.Dead)
            {
                WargodDeathUtility.FinalizeDeath(this.Pawn);
            }
        }
    }
}
