using Electromagnetic.Core;
using HarmonyLib;
using RimWorld.Planet;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HarmonyPatchs
{
    public static class WarlordDeathPatches
    {
        [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
        [HarmonyPriority(900)]
        public static class Pawn_Kill_WargodDeath
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn __instance, DamageInfo? dinfo)
            {
                return !WargodDeathUtility.TryBlockKill(__instance, dinfo);
            }
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.Destroy))]
        [HarmonyPriority(900)]
        public static class Pawn_Destroy_WargodDeath
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn __instance)
            {
                return !WargodDeathUtility.TryBlockDestroy(__instance);
            }
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.TryGetAttackVerb))]
        public static class Pawn_TryGetAttackVerb_WargodDying
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn __instance, ref Verb __result)
            {
                if (!WargodDeathUtility.HasDyingHediff(__instance)) return true;
                __result = null;
                return false;
            }
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.ThreatDisabled))]
        public static class Pawn_ThreatDisabled_WargodDying
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn __instance, ref bool __result)
            {
                if (WargodDeathUtility.HasDyingHediff(__instance)) __result = true;
            }
        }

        [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
        public static class Ability_ActivateLocal_WargodDying
        {
            [HarmonyPrefix]
            public static bool Prefix(Ability __instance)
            {
                return __instance == null || __instance.pawn == null
                    || !WargodDeathUtility.HasDyingHediff(__instance.pawn);
            }
        }

        [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(GlobalTargetInfo) })]
        public static class Ability_ActivateGlobal_WargodDying
        {
            [HarmonyPrefix]
            public static bool Prefix(Ability __instance)
            {
                return __instance == null || __instance.pawn == null
                    || !WargodDeathUtility.HasDyingHediff(__instance.pawn);
            }
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
        [HarmonyPriority(1000)]
        public static class Pawn_PreApplyDamage_WargodDying
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn __instance, ref DamageInfo dinfo, out bool absorbed)
            {
                absorbed = false;
                if (__instance != null && WargodDeathUtility.HasDyingHediff(__instance))
                {
                    absorbed = true;
                    return false;
                }
                if (dinfo.Instigator is Pawn attacker && WargodDeathUtility.HasDyingHediff(attacker))
                {
                    absorbed = true;
                    return false;
                }
                return true;
            }
        }
    }
}
