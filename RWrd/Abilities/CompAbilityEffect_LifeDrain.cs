using Electromagnetic.Core;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.Abilities
{
    public class CompAbilityEffect_LifeDrain : CompAbilityEffect_Electromagnetic
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (this.Caster == null || target.Thing == null) return;

            List<Hediff_Injury> listOutside = this.Caster.health.hediffSet.hediffs
                .OfType<Hediff_Injury>()
                .Where(x => x.Part != null && x.Part.depth == BodyPartDepth.Outside)
                .ToList();
            List<Hediff_Injury> listInside = this.Caster.health.hediffSet.hediffs
                .OfType<Hediff_Injury>()
                .Where(x => x.Part != null && x.Part.depth == BodyPartDepth.Inside)
                .ToList();

            float available = 0f;
            for (int i = 0; i < listOutside.Count; i++) available += listOutside[i].Severity;
            for (int i = 0; i < listInside.Count; i++) available += listInside[i].Severity;
            if (available <= 0f) return;

            float drained = 0f;
            Pawn pawn = target.Thing as Pawn;
            if (pawn != null)
            {
                drained = this.DrainPawn(pawn, available);
            }
            else
            {
                Plant plant = target.Thing as Plant;
                if (plant != null)
                {
                    drained = this.DrainPlant(plant, available);
                }
            }

            if (drained > 0f)
            {
                this.HealCaster(drained, listInside, listOutside);
            }
        }

        private float DrainPawn(Pawn pawn, float amount)
        {
            if (pawn == null || pawn.Dead || amount <= 0f) return 0f;

            List<BodyPartRecord> parts = pawn.health.hediffSet
                .GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Undefined, null, null)
                .Where(p => pawn.health.hediffSet.GetPartHealth(p) > 0f)
                .ToList();

            float drained = 0f;
            int guard = 0;
            while (amount > 0f && parts.Count > 0 && guard++ < 1000)
            {
                BodyPartRecord part = parts.RandomElement();
                float applied = Tools.ApplyTrueDamage(
                    pawn,
                    part,
                    amount,
                    RWrd_DefOf.RWrd_LifeDrain,
                    this.Caster);

                if (applied <= 0f)
                {
                    parts.Remove(part);
                    continue;
                }

                drained += applied;
                amount -= applied;
                if (pawn.Dead) break;
                if (pawn.health.hediffSet.GetPartHealth(part) <= 0f) parts.Remove(part);
            }
            return drained;
        }

        private float DrainPlant(Plant plant, float amount)
        {
            if (plant == null || plant.Destroyed || amount <= 0f) return 0f;
            int damage = Mathf.Min(Mathf.CeilToInt(amount), plant.HitPoints);
            if (damage <= 0) return 0f;

            plant.HitPoints -= damage;
            if (plant.HitPoints <= 0)
            {
                plant.Destroy(DestroyMode.KillFinalize);
            }
            return damage;
        }

        private void HealCaster(float amount, List<Hediff_Injury> inside, List<Hediff_Injury> outside)
        {
            HealFromList(amount, inside, out amount);
            if (amount > 0f) HealFromList(amount, outside, out amount);
        }

        private static void HealFromList(float amount, List<Hediff_Injury> injuries, out float remaining)
        {
            remaining = amount;
            while (remaining > 0f && injuries.Count > 0)
            {
                Hediff_Injury injury = injuries.RandomElement();
                float heal = Mathf.Min(remaining, injury.Severity);
                if (heal <= 0f)
                {
                    injuries.Remove(injury);
                    continue;
                }
                injury.Heal(heal);
                remaining -= heal;
                if (injury.Severity <= 0f || !injury.pawn.health.hediffSet.hediffs.Contains(injury))
                {
                    injuries.Remove(injury);
                }
            }
        }
    }
}
