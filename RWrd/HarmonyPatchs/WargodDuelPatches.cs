using Electromagnetic.HighTitles;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse.AI;
using Verse;

namespace Electromagnetic.HarmonyPatchs
{
    internal class WargodDuelPatches
    {
        [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
        internal static class Thing_TakeDamage_WargodDuel
        {
            [HarmonyPriority(800)]
            private static void Prefix(Thing __instance, DamageInfo dinfo)
            {
                Pawn victim = __instance as Pawn;
                if (victim == null)
                {
                    return;
                }
                GameComponent_WargodDuel duel = GameComponent_WargodDuel.Instance;
                if (duel == null || !duel.IsDuelist(victim))
                {
                    return;
                }
                duel.NotifyDamage(victim, dinfo, false);
            }
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
        internal static class Pawn_Kill_WargodDuel
        {
            [HarmonyPriority(800)]
            private static void Prefix(Pawn __instance, DamageInfo? dinfo)
            {
                if (__instance == null || dinfo == null)
                {
                    return;
                }
                GameComponent_WargodDuel duel = GameComponent_WargodDuel.Instance;
                if (duel == null || !duel.IsDuelist(__instance))
                {
                    return;
                }
                duel.NotifyDamage(__instance, dinfo.Value, true);
            }
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.ThreatDisabled))]
        internal static class Pawn_ThreatDisabled_WargodDuel
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn __instance, IAttackTargetSearcher disabledFor, ref bool __result)
            {
                if (__result)
                {
                    return;
                }
                GameComponent_WargodDuel duel = GameComponent_WargodDuel.Instance;
                if (duel == null)
                {
                    return;
                }
                Thing searcher = disabledFor?.Thing;
                Pawn searcherPawn = searcher as Pawn;
                if (searcherPawn != null)
                {
                    DuelRecord searcherRecord = duel.GetRecord(searcherPawn);
                    if (searcherRecord != null && __instance != searcherRecord.OpponentOf(searcherPawn))
                    {
                        __result = true;
                        return;
                    }
                }
                if (duel.OffLimitsTo(__instance, searcher))
                {
                    __result = true;
                }
            }
        }
    }
}
