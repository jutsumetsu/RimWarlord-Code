using Electromagnetic.Abilities;
using Electromagnetic.Setting;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Electromagnetic.Core
{
    public static class WargodDeathUtility
    {
        public const int ProtectLevel = 50;
        public const int DyingLevel = 15;
        public const int DyingTicks = 1200;
        public const int DefianceInterval = 60;

        private static readonly HashSet<Pawn> finalizing = new HashSet<Pawn>();

        public static bool IsProtected(Pawn pawn)
        {
            if (!RWrdSettings.EnableWargodDeathSystem) return false;
            if (pawn == null || pawn.Dead || pawn.health == null || !pawn.IsHavePowerRoot()) return false;
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null) return false;
            return root.energy.IsUltimate || root.energy.AvailableLevel >= ProtectLevel;
        }

        public static bool CanEnterDying(Pawn pawn)
        {
            if (!RWrdSettings.EnableWargodDeathSystem) return false;
            if (pawn == null || pawn.Dead || pawn.health == null || !pawn.IsHavePowerRoot()) return false;

            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null) return false;

            return root.energy.IsUltimate || root.energy.AvailableLevel >= DyingLevel;
        }
        public static bool IsFinalizing(Pawn pawn)
        {
            return pawn != null && finalizing.Contains(pawn);
        }

        public static bool HasDefianceHediff(Pawn pawn)
        {
            return pawn != null && pawn.health != null
                && pawn.health.hediffSet.HasHediff(RWrd_DefOf.RWrd_WargodDefiance);
        }

        public static bool HasDyingHediff(Pawn pawn)
        {
            return pawn != null && pawn.health != null && pawn.health.hediffSet.HasHediff(RWrd_DefOf.RWrd_WargodDying);
        }

        public static bool HasHeart(Pawn pawn)
        {
            return !MissingPart(pawn, BodyPartDefOf.Heart);
        }

        public static bool HasBrain(Pawn pawn)
        {
            return !MissingBrain(pawn);
        }

        public static bool HasAnyPart(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return false;
            return pawn.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Undefined, null, null).Any();
        }

        public static bool TryBlockKill(Pawn pawn, DamageInfo? dinfo)
        {
            if (!CanEnterDying(pawn) || IsFinalizing(pawn)) return false;
            if (HasDyingHediff(pawn)) return true;

            if (ShouldDefiance(pawn))
            {
                EnsureDefiance(pawn);
                return true;
            }

            if (!ShouldStartDying(pawn)) return true;

            StartDying(pawn);
            return true;
        }

        public static bool TryBlockDestroy(Pawn pawn)
        {
            if (!CanEnterDying(pawn) || IsFinalizing(pawn)) return false;
            if (HasDyingHediff(pawn)) return true;

            if (ShouldDefiance(pawn))
            {
                EnsureDefiance(pawn);
                return true;
            }

            if (!ShouldStartDying(pawn)) return true;

            StartDying(pawn);
            return true;
        }

        public static void Kill(Pawn pawn, DamageInfo? dinfo)
        {
            if (pawn == null || pawn.Dead) return;
            pawn.Kill(dinfo);
        }
        public static void RemoveDyingHediff(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;
            Hediff dying = pawn.health.hediffSet.GetFirstHediffOfDef(RWrd_DefOf.RWrd_WargodDying);
            if (dying != null) pawn.health.RemoveHediff(dying);
        }
        public static void FinalizeDeath(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || finalizing.Contains(pawn)) return;
            finalizing.Add(pawn);
            try
            {
                RemoveDyingHediff(pawn);
                if (!pawn.Dead) pawn.Kill(null);
            }
            finally
            {
                finalizing.Remove(pawn);
            }
        }

        public static void ForceKill(Pawn pawn, DamageInfo? dinfo = null)
        {
            if (pawn == null || pawn.Dead) return;
            finalizing.Add(pawn);
            try
            {
                RemoveDyingHediff(pawn);
                pawn.Kill(dinfo);
            }
            finally
            {
                finalizing.Remove(pawn);
            }
        }

        public static void ForceDestroy(Pawn pawn, DestroyMode mode = DestroyMode.Vanish)
        {
            if (pawn == null || pawn.Destroyed) return;
            finalizing.Add(pawn);
            try
            {
                RemoveDyingHediff(pawn);
                pawn.Destroy(mode);
            }
            finally
            {
                finalizing.Remove(pawn);
            }
        }
        public static void EnsureDefiance(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.health == null) return;
            if (HasDyingHediff(pawn)) return;
            if (pawn.health.hediffSet.HasHediff(RWrd_DefOf.RWrd_WargodDefiance)) return;
            pawn.health.AddHediff(HediffMaker.MakeHediff(RWrd_DefOf.RWrd_WargodDefiance, pawn));
        }

        public static void ForceDying(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.health == null) return;
            if (HasDyingHediff(pawn)) return;
            StartDying(pawn);
        }
        public static void StartDying(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.health == null) return;
            if (HasDyingHediff(pawn)) return;

            Hediff old = pawn.health.hediffSet.GetFirstHediffOfDef(RWrd_DefOf.RWrd_WargodDefiance);
            if (old != null) pawn.health.RemoveHediff(old);

            Hediff dying = HediffMaker.MakeHediff(RWrd_DefOf.RWrd_WargodDying, pawn);
            pawn.health.AddHediff(dying);

            if (!pawn.IsPlayerControlled && pawn.jobs != null)
            {
                if (pawn.jobs.curJob != null)
                {
                    pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
                }
                pawn.jobs.ClearQueuedJobs();
            }

            RestoreHeadForDignity(pawn);
        }

        public static void TickDefiance(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.health == null) return;
            if (!IsProtected(pawn))
            {
                RemoveDefiance(pawn);
                return;
            }

            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null) return;
            if (root.energy.IsUltimate)
            {
                RemoveDefiance(pawn);
                return;
            }

            bool heart = HasHeart(pawn);
            bool brain = HasBrain(pawn);
            if (!heart && !brain)
            {
                StartDying(pawn);
                return;
            }
            if (heart && brain)
            {
                RemoveDefiance(pawn);
                return;
            }
            if (root.energy.energy <= 0f)
            {
                StartDying(pawn);
                return;
            }

            float max = root.energy.MaxAvailableEnergy;
            if (max <= 0f)
            {
                StartDying(pawn);
                return;
            }
            float flow = root.energy.MaxPowerFlow > 0
                ? (float)root.energy.powerflow / root.energy.MaxPowerFlow
                : 0f;
            float percent = Mathf.Lerp(5f, 10f, Mathf.Clamp01(flow));
            root.energy.SetEnergy(-(max * percent / 100f));
            if (root.energy.energy <= 0f) StartDying(pawn);
        }
        private static void RestoreHeadForDignity(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.RaceProps?.body == null) return;

            BodyPartRecord head = pawn.RaceProps.body.AllParts
                .FirstOrDefault(p => p.def == BodyPartDefOf.Head);
            BodyPartRecord brain = pawn.RaceProps.body.AllParts
                .FirstOrDefault(p => p.def.tags != null
                    && p.def.tags.Contains(BodyPartTagDefOf.ConsciousnessSource));
            if (head == null || brain == null) return;
            if (!Tools.IsPartDestroyed(pawn, head) || !Tools.IsPartDestroyed(pawn, brain)) return;

            pawn.health.RestorePart(head, null, false);
            pawn.health.AddHediff(HediffDefOf.MissingBodyPart, brain);
            pawn.Drawer.renderer.SetAllGraphicsDirty();
        }

        private static bool ShouldStartDying(Pawn pawn)
        {
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null) return false;

            if (root.energy.IsUltimate) return !HasAnyPart(pawn);

            int level = root.energy.AvailableLevel;
            bool heart = HasHeart(pawn);
            bool brain = HasBrain(pawn);

            if (level < 25) return true;
            if (level < 50) return !heart || !brain;
            return !heart && !brain;
        }

        private static bool ShouldDefiance(Pawn pawn)
        {
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null || root.energy.IsUltimate) return false;
            if (root.energy.AvailableLevel < ProtectLevel) return false;
            bool heart = HasHeart(pawn);
            bool brain = HasBrain(pawn);
            return heart != brain && root.energy.energy > 0f;
        }

        private static bool MissingPart(Pawn pawn, BodyPartDef def)
        {
            if (pawn == null || pawn.RaceProps == null || pawn.RaceProps.body == null) return false;
            List<BodyPartRecord> parts = pawn.RaceProps.body.AllParts.Where(p => p.def == def).ToList();
            if (parts.Count == 0) return false;
            return parts.All(p => pawn.health.hediffSet.PartIsMissing(p));
        }

        private static bool MissingBrain(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps == null || pawn.RaceProps.body == null) return false;
            List<BodyPartRecord> parts = pawn.RaceProps.body.AllParts
                .Where(p => p.def.tags.Contains(BodyPartTagDefOf.ConsciousnessSource))
                .ToList();
            if (parts.Count == 0) return false;
            return parts.All(p => pawn.health.hediffSet.PartIsMissing(p));
        }

        private static void RemoveDefiance(Pawn pawn)
        {
            Hediff old = pawn.health.hediffSet.GetFirstHediffOfDef(RWrd_DefOf.RWrd_WargodDefiance);
            if (old != null) pawn.health.RemoveHediff(old);
        }
    }
}
