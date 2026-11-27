using Electromagnetic.HighTitles;
using Electromagnetic.ModExtension;
using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.HarmonyPatchs
{
    internal class HighTitlePatches
    {
        [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn),
                new Type[] { typeof(PawnGenerationRequest) })]
        internal static class PawnGenerator_GeneratePawn_HighTitlePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn __result)
            {
                if (__result == null)
                {
                    return;
                }
                WargodKindCustom ext = __result.kindDef != null
                    ? __result.kindDef.GetModExtension<WargodKindCustom>()
                    : null;
                if (ext == null)
                {
                    return;
                }
                HighTitleSystem system = HighTitleSystem.Instance;
                if (system == null)
                {
                    return;
                }
                if (ext.isWargod)
                {
                    system.TryGrantWargod(__result);
                }
                if (ext.isTribeLeader && __result.Faction != null)
                {
                    system.TryGrantTribeLeader(__result, __result.Faction);
                    HighTitleSystem.EnsureTribeLeaderRoyalTitle(__result, __result.Faction);
                }
            }
        }

        [HarmonyPatch(typeof(Faction), nameof(Faction.TryGenerateNewLeader))]
        internal static class Faction_TryGenerateNewLeader_HighTitlePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Faction __instance, ref bool __result)
            {
                HighTitleSystem system = HighTitleSystem.Instance;
                if (system == null)
                {
                    return true;
                }
                HighTitle title = system.GetTribeLeaderTitle(__instance);
                if (title == null || title.holder == null || !title.holder.Dead)
                {
                    return true;
                }
                Pawn heir = HighTitleInheritance.GetEligibleHeir(title);
                if (heir == null)
                {
                    return true;
                }
                system.Transfer(title, heir);
                __instance.leader = heir;
                __result = true;
                return false;
            }

            [HarmonyPostfix]
            private static void Postfix(Faction __instance, bool __result)
            {
                if (!__result || __instance.leader == null)
                {
                    return;
                }
                HighTitleSystem system = HighTitleSystem.Instance;
                if (system == null)
                {
                    return;
                }
                HighTitle title = system.GetTribeLeaderTitle(__instance);
                if (title != null && title.holder != __instance.leader)
                {
                    system.Transfer(title, __instance.leader);
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.AssignHeirIfNone))]
        internal static class Pawn_RoyaltyTracker_AssignHeirIfNone_Patch
        {
            [HarmonyPrefix]
            private static bool Prefix(RoyalTitleDef t)
            {
                return t != null && t.canBeInherited;
            }
        }

        [HarmonyPatch(typeof(ExpectationsUtility), nameof(ExpectationsUtility.CurrentExpectationFor),
            new Type[] { typeof(Pawn) })]
        internal static class ExpectationsUtility_CurrentExpectationFor_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn p, ref ExpectationDef __result)
            {
                if (!HighTitleUtility.IsWargod(p) || p.Faction != Faction.OfPlayer)
                {
                    return;
                }
                ExpectationDef skyHigh = DefDatabase<ExpectationDef>.GetNamedSilentFail("SkyHigh");
                if (skyHigh != null && (__result == null || __result.order < skyHigh.order))
                {
                    __result = skyHigh;
                }
            }
        }

        [HarmonyPatch(typeof(MeditationFocusTypeAvailabilityCache), "PawnCanUseInt")]
        internal static class MeditationFocusTypeAvailabilityCache_PawnCanUseInt_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn p, MeditationFocusDef type, ref bool __result)
            {
                if (!__result && type != null && type.requiresRoyalTitle && HighTitleUtility.IsWargod(p))
                {
                    __result = true;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_GuestTracker), nameof(Pawn_GuestTracker.SetGuestStatus))]
        internal static class Pawn_GuestTracker_SetGuestStatus_Patch
        {
            [HarmonyPrefix]
            private static void Prefix(Pawn_GuestTracker __instance, Faction newHost,
                GuestStatus guestStatus, out bool __state)
            {
                __state = guestStatus == GuestStatus.Prisoner
                    && !(__instance.IsPrisoner && newHost == __instance.HostFaction);
            }

            [HarmonyPostfix]
            private static void Postfix(Pawn_GuestTracker __instance, bool __state, Pawn ___pawn)
            {
                if (!__state || ___pawn == null)
                {
                    return;
                }
                if (HighTitleUtility.IsWargod(___pawn))
                {
                    __instance.resistance += 75f;
                }
            }
        }
        private const float BaseThreshold = 1200f;
        private const float PerWargodBonus = 0.35f;
        private const float MaxMultiplier = 2.5f;

        [HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "TryExecuteWorker")]
        internal static class IncidentWorker_RaidEnemy_WargodPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(IncidentParms parms)
            {
                if (parms == null || parms.faction == null || parms.target == null)
                {
                    return true;
                }
                if (!parms.faction.def.humanlikeFaction)
                {
                    return true;
                }
                if (parms.faction.def.defName != null && parms.faction.def.defName.Contains("RWrd"))
                {
                    return true;
                }
                int wargods = CountColonyWargods(parms.target);
                if (wargods <= 0)
                {
                    return true;
                }
                float multiplier = Mathf.Min(1f + PerWargodBonus * wargods, MaxMultiplier);
                if (parms.points < BaseThreshold * multiplier)
                {
                    return false;
                }
                parms.points *= multiplier;
                return true;
            }
        }

        private static int CountColonyWargods(IIncidentTarget target)
        {
            Map map = target as Map;
            if (map == null)
            {
                return 0;
            }
            int count = 0;
            List<Pawn> pawns = map.mapPawns.AllPawnsSpawned.ToList();
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn != null && pawn.Faction == Faction.OfPlayer && HighTitleUtility.IsWargod(pawn))
                {
                    count++;
                }
            }
            return count;
        }
    }
}
