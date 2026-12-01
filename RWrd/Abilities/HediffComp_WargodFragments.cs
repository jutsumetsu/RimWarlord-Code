using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static Electromagnetic.HarmonyPatchs.Pawn_Patch;
using UnityEngine;
using Verse;
using Electromagnetic.Setting;
using Electromagnetic.Core;

namespace Electromagnetic.Abilities
{
    public class HediffCompProperties_WargodFragments : HediffCompProperties
    {
        public int minInterval = 130;
        public int maxInterval = 200;

        public HediffCompProperties_WargodFragments()
        {
            this.compClass = typeof(HediffComp_WargodFragments);
        }
    }

    public class HediffComp_WargodFragments : HediffComp
    {
        private int ticksUntilFragment;

        public HediffCompProperties_WargodFragments Props
        {
            get
            {
                return (HediffCompProperties_WargodFragments)this.props;
            }
        }

        public override void CompPostMake()
        {
            base.CompPostMake();
            this.ticksUntilFragment = Rand.Range(this.Props.minInterval, this.Props.maxInterval);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (!RWrdSettings.PowerfulPersonFragments) return;

            Pawn pawn = this.Pawn;
            if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map == null) return;

            if (this.ticksUntilFragment > 0)
            {
                this.ticksUntilFragment--;
                return;
            }

            Tools.SpawnFragment(pawn);
            this.ticksUntilFragment = Rand.Range(this.Props.minInterval, this.Props.maxInterval);
        }
    }
}
