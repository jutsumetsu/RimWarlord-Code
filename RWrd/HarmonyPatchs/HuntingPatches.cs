using Electromagnetic.Core;
using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HarmonyPatchs
{
    public static class WargodHuntingPatches
    {
        private static Ability GetHuntingLightning(Pawn pawn)
        {
            if (pawn == null || !pawn.IsHavePowerRoot()) return null;
            if (!pawn.IsPlayerControlled) return null;
            if (pawn.workSettings == null || !pawn.workSettings.WorkIsActive(WorkTypeDefOf.Hunting)) return null;

            if (pawn.equipment != null && pawn.equipment.Primary != null)
            {
                ThingDef weapon = pawn.equipment.Primary.def;
                Verb primary = pawn.equipment.PrimaryEq.PrimaryVerb;
                if (weapon.IsRangedWeapon && primary.HarmsHealth() && !primary.UsesExplosiveProjectiles())
                {
                    return null;
                }
            }

            Ability ability = pawn.abilities?.GetAbility(RWrd_DefOf.RWrd_Ability_LightingBolt);
            if (ability == null || !ability.CanCast) return null;
            return ability;
        }

        [HarmonyPatch(typeof(WorkGiver_HunterHunt), nameof(WorkGiver_HunterHunt.HasHuntingWeapon))]
        public static class WorkGiver_HunterHunt_HasHuntingWeapon
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn p, ref bool __result)
            {
                if (__result) return;
                if (GetHuntingLightning(p) != null) __result = true;
            }
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.TryGetAttackVerb))]
        public static class Pawn_TryGetAttackVerb_WargodHunt
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn __instance, Thing target, ref Verb __result)
            {
                if (target == null) return true;
                if (__instance.CurJobDef != JobDefOf.Hunt) return true;

                Ability ability = GetHuntingLightning(__instance);
                if (ability == null) return true;
                if (!ability.CanApplyOn(new LocalTargetInfo(target))) return true;

                __result = ability.verb;
                return false;
            }
        }
    }
}
