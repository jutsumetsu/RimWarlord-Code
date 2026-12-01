using System;
using System.Collections.Generic;
using System.Reflection;
using Electromagnetic.Core;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace Electromagnetic.HarmonyPatchs
{
    [HarmonyPatch]
    public class PostFix_EBFEndpoints_GetMaxHealthWithEBF
    {
        public static bool Prepare()
        {
            return ModDetector.EBFIsLoaded;
        }
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method("EBF.EBFEndpoints:GetMaxHealthWithEBF", null, null);
        }
        [HarmonyPostfix]
        public static void Postfix(BodyPartRecord record, Pawn pawn, ref float __result)
        {
            if (pawn.IsHavePowerRoot())
            {
                Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
                int pff = root.energy.PowerFlowFactor();
                int level = root.energy.AvailableLevel + root.energy.FinalLevelOffset + 1;
                int multiplier = pff + level;
                if (root.energy.IsUltimate)
                {
                    multiplier *= 2;
                    __result += Mathf.Floor(root.energy.PowerEnergy);
                }
                __result *= multiplier;
                if (root.energy.AvailableLevel >= 50)
                {
                    if (Pawn_Patch.shellParts.Contains(record.def.defName)) __result *= 10;
                    if (record.def.defName == "Heart") __result *= 5;
                }
            }
        }
    }
}
