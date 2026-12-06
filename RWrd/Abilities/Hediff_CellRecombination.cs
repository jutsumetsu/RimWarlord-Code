using Electromagnetic.Core;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.Abilities
{
    public class Hediff_CellRecombination : Hediff_TargetBase
    {
        public bool permanent;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref permanent, "permanent", false);
        }

        public bool HealOnce()
        {
            if (WargodDeathUtility.HasDyingHediff(this.pawn)) return false;
            int level = 0;
            float multiper = 1;
            if (this.root != null)
            {
                level = this.root.energy.AvailableLevel + this.root.energy.FinalLevelOffset;
                multiper = 1.25f - level * 0.01f;
            }
            bool healed = false;
            List<Hediff_Injury> list = this.pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList<Hediff_Injury>();
            if (list.Any())
            {
                if (this.root != null)
                {
                    float lf1 = Mathf.Max(level - 25, 0);
                    if (this.root.energy.IsUltimate)
                    {
                        lf1 += Mathf.Floor(this.root.energy.PowerEnergy);
                        lf1 *= Mathf.Floor(this.root.energy.PowerFlowFactor(true) / 2);
                    }
                    /*float MCF = root.pawn.GetStatValue(StatDefOf.MeleeCooldownFactor);
                    int APS = (int)Math.Ceiling(1 / (20 * MCF));
                    if (APS > 1) lf1 *= APS;*/
                    float lf2 = lf1 * 2f;
                    float healPoint = Mathf.Ceil(UnityEngine.Random.Range(40f + lf1, 41f + lf2));
                    int healCount = 1;
                    if (level < 25)
                    {
                        healPoint = Mathf.Ceil(UnityEngine.Random.Range(40f + lf2, 41f + lf1));
                        HealInjury(list.RandomElement<Hediff_Injury>(), healPoint);
                    }
                    else
                    {
                        healCount += Mathf.FloorToInt(level / 25);
                        for (int i = 0; i < healCount; i++)
                        {
                            HealInjury(list.RandomElement<Hediff_Injury>(), healPoint);
                        }
                    }
                }
                else
                {
                    HealInjury(list.RandomElement<Hediff_Injury>(), 30f);
                }
                healed = true;
            }
            if (level >= 25)
            {
                List<BodyPartRecord> nonMissingParts = this.pawn.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Undefined, null, null).ToList<BodyPartRecord>();
                List<BodyPartRecord> list2;
                if (level >= 50 || this.root.energy.completerealm >= 0.5f)
                {
                    list2 = (from x in this.pawn.def.race.body.AllParts
                             where this.pawn.health.hediffSet.PartIsMissing(x) && nonMissingParts.Contains(x.parent) && !this.pawn.health.hediffSet.AncestorHasDirectlyAddedParts(x)
                             select x).ToList<BodyPartRecord>();
                }
                else
                {
                    list2 = (from x in this.pawn.def.race.body.AllParts
                             where this.pawn.health.hediffSet.PartIsMissing(x) && nonMissingParts.Contains(x.parent) && !this.pawn.health.hediffSet.AncestorHasDirectlyAddedParts(x) && (x.depth != BodyPartDepth.Inside) && !x.IsInGroup(BodyPartGroupDefOf.Torso) && !x.IsInGroup(BodyPartGroupDefOf.UpperHead)
                             select x).ToList<BodyPartRecord>();
                }
                if (list2.Any())
                {
                    BodyPartRecord part = list2.RandomElement<BodyPartRecord>();
                    float discount = 0.01f * (110 - level);
                    int reduceEnergy = Mathf.CeilToInt(part.coverageAbsWithChildren * 2500 * discount);
                    if (reduceEnergy <= this.root.energy.energy)
                    {
                        this.pawn.health.RestorePart(part, null, true);
                        this.pawn.Drawer.renderer.SetAllGraphicsDirty();
                        this.root.energy.SetEnergy(-reduceEnergy);
                        this.root.energy.AddExpToPool(0.1f * (reduceEnergy));
                        if (part != null && !this.pawn.health.hediffSet.PartIsMissing(part))
                        {
                            Hediff hediff = HediffMaker.MakeHediff(RWrd_DefOf.RWrd_Regenerating, this.pawn, part);
                            BodyPartDef bodyPart = part.def;
                            float maxHealth = bodyPart.GetMaxHealth(this.pawn);
                            float severity = maxHealth - 1f;
                            if (severity >= maxHealth)
                            {
                                severity = DecrementFloat(maxHealth);
                            }
                            if (bodyPart.defName == "Heart")
                            {
                                severity = maxHealth * 0.5f;
                            }
                            hediff.Severity = severity;
                            if (bodyPart.defName != "Brain") this.pawn.health.AddHediff(hediff, null, null, null);
                        }
                        healed = true;
                    }
                }
            }
            if (healed)
            {
                FleckMaker.ThrowMetaIcon(this.pawn.Position, this.pawn.Map, FleckDefOf.HealingCross, 0.42f);
            }
            return healed;
        }
        private static float DecrementFloat(float value)
        {
            int bits = BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
            if (bits > 0) bits--;
            return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        }
        private static void HealInjury(Hediff_Injury injury, float healPoint)
        {
            int count = injury is Hediff_MergedInjury merged ? Mathf.Max(1, merged.mergedCount) : 1;
            injury.Heal(healPoint * count);
        }

        public override void PostTick()
        {
            base.PostTick();
            float multiper = 1;
            if (this.root != null)
            {
                int level = this.root.energy.AvailableLevel + this.root.energy.FinalLevelOffset;
                multiper = 1.25f - level * 0.01f;
            }
            int timeInterval = (int)Math.Ceiling(125 * multiper);
            if (Find.TickManager.TicksGame % timeInterval == 0)
            {
                HealOnce();
            }
        }
    }
    public class Hediff_MergedInjury : Hediff_Injury
    {
        public int mergedCount = 1;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref mergedCount, "mergedCount", 1);
        }
    }
}
