using Electromagnetic.Core;
using Electromagnetic.UI;
using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse.AI;
using Verse;

namespace Electromagnetic.HarmonyPatchs
{
    internal static class AtomSplitConstructionPatches
    {
        private static bool IsEnabled(Pawn pawn)
        {
            return pawn != null && pawn.IsHavePowerRoot() && pawn.GetPowerRoot().atomSplitConstruction;
        }

        private static bool CanPay(Pawn pawn, ThingDef building)
        {
            if (!IsEnabled(pawn) || building == null)
            {
                return false;
            }
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null)
            {
                return false;
            }
            float cost = Dialog_SelectThings.CalculateValueToShow(building);
            return cost > 0f && root.energy.energy >= cost;
        }

        private static bool TrySpend(Pawn pawn, ThingDef building, out float cost)
        {
            cost = 0f;
            if (!CanPay(pawn, building))
            {
                return false;
            }
            cost = Dialog_SelectThings.CalculateValueToShow(building);
            pawn.GetPowerRoot().energy.SetEnergy(-cost);
            return true;
        }

        private static bool TryCompleteBlueprint(Pawn pawn, Blueprint_Build blueprint)
        {
            ThingDef building = blueprint?.def?.entityDefToBuild as ThingDef;
            if (building == null || building.category != ThingCategory.Building)
            {
                return false;
            }
            if (!TrySpend(pawn, building, out float cost))
            {
                return false;
            }
            if (!blueprint.TryReplaceWithSolidThing(pawn, out Thing created, out _))
            {
                pawn.GetPowerRoot()?.energy?.SetEnergy(cost);
                return false;
            }
            if (created is Frame frame)
            {
                frame.CompleteConstruction(pawn);
            }
            return true;
        }

        private static bool TryCompleteFrame(Pawn pawn, Frame frame)
        {
            ThingDef building = frame?.def?.entityDefToBuild as ThingDef;
            if (building == null || building.category != ThingCategory.Building)
            {
                return false;
            }
            if (!TrySpend(pawn, building, out _))
            {
                return false;
            }
            frame.CompleteConstruction(pawn);
            return true;
        }

        private static bool CanTakeBlueprint(Pawn pawn, Thing t)
        {
            Blueprint_Build blueprint = t as Blueprint_Build;
            if (blueprint == null || pawn == null || blueprint.Faction != pawn.Faction)
            {
                return false;
            }
            if (!(blueprint.def.entityDefToBuild is ThingDef building) || building.category != ThingCategory.Building)
            {
                return false;
            }
            if (!GenConstruct.CanTouchTargetFromValidCell(blueprint, pawn))
            {
                return false;
            }
            if (GenConstruct.FirstBlockingThing(blueprint, pawn) != null)
            {
                return false;
            }
            return CanPay(pawn, building);
        }

        [HarmonyPatch(typeof(WorkGiver_ConstructDeliverResourcesToBlueprints), nameof(WorkGiver_ConstructDeliverResourcesToBlueprints.HasJobOnThing))]
        internal static class BlueprintHasJobPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Pawn pawn, Thing t, bool forced, ref bool __result)
            {
                if (!CanTakeBlueprint(pawn, t))
                {
                    return true;
                }
                __result = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(WorkGiver_ConstructDeliverResourcesToBlueprints), nameof(WorkGiver_ConstructDeliverResourcesToBlueprints.JobOnThing))]
        internal static class BlueprintJobPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Pawn pawn, Thing t, bool forced, ref Job __result)
            {
                if (!CanTakeBlueprint(pawn, t))
                {
                    return true;
                }
                __result = JobMaker.MakeJob(JobDefOf.PlaceNoCostFrame, t);
                return false;
            }
        }

        [HarmonyPatch(typeof(WorkGiver_ConstructFinishFrames), nameof(WorkGiver_ConstructFinishFrames.JobOnThing))]
        internal static class FrameJobPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Pawn pawn, Thing t, bool forced, ref Job __result)
            {
                Frame frame = t as Frame;
                if (frame == null || pawn == null || frame.Faction != pawn.Faction)
                {
                    return true;
                }
                if (!(frame.def.entityDefToBuild is ThingDef building) || building.category != ThingCategory.Building)
                {
                    return true;
                }
                if (!CanPay(pawn, building))
                {
                    return true;
                }
                __result = JobMaker.MakeJob(JobDefOf.FinishFrame, t);
                return false;
            }
        }

        [HarmonyPatch(typeof(JobDriver_PlaceNoCostFrame), "MakeNewToils")]
        internal static class PlaceNoCostFramePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(JobDriver_PlaceNoCostFrame __instance, ref IEnumerable<Toil> __result)
            {
                Pawn pawn = __instance.pawn;
                Blueprint_Build blueprint = __instance.job.GetTarget(TargetIndex.A).Thing as Blueprint_Build;
                if (!IsEnabled(pawn) || blueprint == null)
                {
                    return true;
                }
                if (!TryCompleteBlueprint(pawn, blueprint))
                {
                    return true;
                }
                __result = Enumerable.Empty<Toil>();
                return false;
            }
        }

        [HarmonyPatch(typeof(JobDriver_ConstructFinishFrame), "MakeNewToils")]
        internal static class ConstructFinishFramePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(JobDriver_ConstructFinishFrame __instance, ref IEnumerable<Toil> __result)
            {
                Pawn pawn = __instance.pawn;
                Frame frame = __instance.job.GetTarget(TargetIndex.A).Thing as Frame;
                if (!IsEnabled(pawn) || frame == null)
                {
                    return true;
                }
                if (!TryCompleteFrame(pawn, frame))
                {
                    return true;
                }
                __result = Enumerable.Empty<Toil>();
                return false;
            }
        }
    }
}
