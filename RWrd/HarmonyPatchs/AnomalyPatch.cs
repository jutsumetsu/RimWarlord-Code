using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;
using Verse.AI;
using Electromagnetic.Core;

namespace Electromagnetic.HarmonyPatchs
{
    public static class AnomalyPatch
    {
        [HarmonyPatch(typeof(GameComponent_Anomaly), nameof(GameComponent_Anomaly.Hypnotize))]
        internal static class GameComponent_Anomaly_Hypnotize_BarrierPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Pawn pawn, Pawn instigator, int ticks)
            {
                return pawn == null || !pawn.IsUltimate();
            }
        }
        [HarmonyPatch(typeof(JobDriver_UnnaturalCorpseAttack), "MakeNewToils")]
        internal static class JobDriver_UnnaturalCorpseAttack_BarrierPatch
        {
            [HarmonyPostfix]
            private static void Postfix(JobDriver_UnnaturalCorpseAttack __instance, ref IEnumerable<Toil> __result)
            {
                __result = GuardStages(__instance, __result);
            }

            private static IEnumerable<Toil> GuardStages(JobDriver_UnnaturalCorpseAttack driver, IEnumerable<Toil> stages)
            {
                int index = 0;
                foreach (Toil stage in stages)
                {
                    Toil current = stage;

                    current.AddEndCondition(delegate
                    {
                        Pawn victim = driver.job.targetA.Pawn;
                        if (victim == null || !victim.IsUltimate())
                        {
                            return JobCondition.Ongoing;
                        }

                        Find.Anomaly.EndHypnotize(victim);
                        return JobCondition.Incompletable;
                    });

                    index++;
                    yield return current;
                }
            }
        }
        [HarmonyPatch(typeof(JobGiver_UnnaturalCorpseAttack), "TryGiveJob")]
        internal static class JobGiver_UnnaturalCorpseAttack_BarrierPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Pawn pawn, ref Job __result)
            {
                if (pawn == null) return true;
                if (!Find.Anomaly.TryGetUnnaturalCorpseTrackerForAwoken(pawn, out UnnaturalCorpseTracker tracker))
                {
                    return true;
                }

                Pawn haunted = tracker.Haunted;
                if (haunted == null || !haunted.IsUltimate())
                {
                    return true;
                }

                __result = null;
                return false;
            }
        }
    }
}
