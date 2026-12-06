using Electromagnetic.Core;
using Electromagnetic.Factions;
using Electromagnetic.ModExtension;
using Electromagnetic.UI;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HarmonyPatchs
{
    public class FactionPatch
    {
        //派系文化图标补丁-Def
        [HarmonyPatch(typeof(IdeoFoundation))]
        [HarmonyPatch(nameof(IdeoFoundation.GetRandomIconDef))]
        class FactionIconDefPatch
        {
            [HarmonyPostfix]
            public static void Postfix(Ideo ideo, ref IdeoIconDef __result)
            {
                if (ModsConfig.IdeologyActive)
                {
                    string IdeoName = ideo.name;
                    if (ModDetector.BaakIsLoaded)
                    {
                        if (IdeoName == RWrd_DefOf.RWrd_Faction_Empire_Baak.ideoName)
                        {
                            __result = RWrd_DefOf.DownBurst;
                        }
                    }
                }
            }

        }
        //派系文化图标补丁-颜色
        [HarmonyPatch(typeof(IdeoFoundation))]
        [HarmonyPatch(nameof(IdeoFoundation.GetRandomColorDef))]
        class FactionIconColorPatch
        {
            [HarmonyPostfix]
            public static void Postfix(Ideo ideo, ref ColorDef __result)
            {
                if (ModsConfig.IdeologyActive)
                {
                    string IdeoName = ideo.name;
                    if (ModDetector.BaakIsLoaded)
                    {
                        if (IdeoName == RWrd_DefOf.RWrd_Faction_Empire_Baak.ideoName) 
                        {
                            __result = RWrd_DefOf.BaakRed;
                        }
                    }
                }
            } 

        }
        private static void ApplyIdeoCustom(Ideo ideo, IdeoGenerationParms parms)
        {
            if (!ModsConfig.IdeologyActive) return;
            if (ideo == null || parms.forFaction == null) return;
            IdeoCustom custom = parms.forFaction.GetModExtension<IdeoCustom>();
            if (custom != null) ideo.resolveRWrdIdeoCustom(custom);
        }
        //派系文化修正补丁
        [HarmonyPatch(typeof(IdeoGenerator), nameof(IdeoGenerator.MakeFixedIdeo))]
        class FactionIdeoPatch
        {
            [HarmonyPostfix]
            public static void Postfix(Ideo __result, IdeoGenerationParms parms)
            {
                if (ModsConfig.IdeologyActive)
                {
                    string IdeoName = __result.name;
                    if (ModDetector.BaakIsLoaded)
                    {
                        if (IdeoName == RWrd_DefOf.RWrd_Faction_Empire_Baak.ideoName)
                        {
                            List<Precept_Ritual> rituals = __result.GetAllPreceptsOfType<Precept_Ritual>().ToList();
                            for (int i = 0; i < rituals.Count() ; i++)
                            {
                                if (rituals[i].def == RWrd_DefOf.Festival)
                                {
                                    __result.RemovePrecept(rituals[i]);
                                }
                            }
                            if (__result.GetPrecept(RWrd_DefOf.IdeoRole_Moralist) is Precept_RoleSingle moralist)
                            {
                                moralist.SetName("RWrd_BaakMoralist".Translate());
                            }
                            if (__result.GetPrecept(PreceptDefOf.Funeral) is Precept_Ritual funeral)
                            {
                                funeral.SetName("RWrd_Funeral".Translate());
                            }
                            if (__result.GetPrecept(PreceptDefOf.IdeoBuilding) is Precept_Building building)
                            {
                                building.ThingDef = RWrd_DefOf.Altar_Grand;
                                building.SetName(RWrd_DefOf.Altar_Grand.label);
                            }
                            if (__result.GetPrecept(RWrd_DefOf.IdeoRitualSeat) is Precept_RitualSeat ritualSeat)
                            {
                                ritualSeat.ThingDef = RWrd_DefOf.Pew;
                            }

                            __result.SetIcon(RWrd_DefOf.DownBurst, RWrd_DefOf.BaakRed);
                        }
                    }
                    FactionPatch.ApplyIdeoCustom(__result, parms);
                }
            }
        }
        [HarmonyPatch(typeof(IdeoGenerator), nameof(IdeoGenerator.GenerateIdeo))]
        class GeneratedIdeoPatch
        {
            [HarmonyPostfix]
            public static void Postfix(Ideo __result, IdeoGenerationParms parms)
            {
                ApplyIdeoCustom(__result, parms);
            }
        }
        //派系初始关系补丁
        [HarmonyPatch(typeof(RimWorld.Faction), nameof(RimWorld.Faction.TryMakeInitialRelationsWith))]
        class FactionInitialRelationPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(RimWorld.Faction __instance, RimWorld.Faction other)
            {
                bool result = true;
                if (RimWorld.Faction.OfPlayerSilentFail == null)
                {
                    if (__instance.def.isPlayer && __instance.def.HasModExtension<RelationCustom>())
                    {
                        FactionDef overlord = __instance.def.GetModExtension<RelationCustom>().overlord;
                        if (overlord != null)
                        {
                            Log.Message($"Player faction's overlord: {overlord.defName}");
                            if (__instance.RelationWith(other, true) != null)
                            {
                                return result;
                            }
                            if (other.def == overlord) Tools.MakeAllyRelation(__instance, other);
                        }
                    }
                }
                /*if (__instance.def.HasModExtension<RelationCustom>())
                {
                    List<FactionDef> forcedAllies = __instance.def.GetModExtension<RelationCustom>().forcedAllies;
                    for (int i = 0; i < forcedAllies.Count; i++)
                    {
                        if (other.def == forcedAllies[i]) Tools.MakeAllyRelation(__instance, other);
                    }
                }*/
                return result;

            }
        }
        //通讯台好感度花费补丁
        [HarmonyPatch(typeof(RimWorld.Faction), nameof(RimWorld.Faction.CalculateAdjustedGoodwillChange))]
        class CommsConsolePatch
        {
            [HarmonyPostfix]
            public static void Postfix(RimWorld.Faction __instance, RimWorld.Faction other, ref int __result, int goodwillChange)
            {
                if (goodwillChange >= 0) return;
                if (__instance.IsPlayer)
                {
                    RimWorld.Faction overlord = RWrd_FactionUtility.GetOverlord(__instance);
                    if (overlord != null && other == overlord) __result = 0;
                }
            }
        }
        // 通讯台认主选项
        [HarmonyPatch(typeof(FactionDialogMaker), nameof(FactionDialogMaker.FactionDialogFor))]
        public static class FactionDialogMaker_JoinVassal_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn negotiator, RimWorld.Faction faction, ref DiaNode __result)
            {
                if (__result == null)
                {
                    return;
                }

                InsertOption(__result, RWrd_VassalDialog.TryMakeLeaveOption(negotiator, faction));
                InsertOption(__result, RWrd_VassalDialog.TryMakeJoinOption(negotiator, faction));
            }

            private static void InsertOption(DiaNode node, DiaOption option)
            {
                if (option == null)
                {
                    return;
                }
                int index = node.options.Count;
                if (index > 0 && node.options[index - 1].resolveTree)
                {
                    index--;
                }
                node.options.Insert(index, option);
            }
        }
        //宗主锁定好感补丁
        [HarmonyPatch(typeof(RimWorld.Faction), nameof(RimWorld.Faction.CanChangeGoodwillFor))]
        class OverlordFactionLockGoodwillPatch
        {
            [HarmonyPostfix]
            public static void Postfix(RimWorld.Faction __instance, ref bool __result, RimWorld.Faction other)
            {
                RimWorld.Faction overlord = RWrd_FactionUtility.GetOverlord(RimWorld.Faction.OfPlayer);
                if (overlord == null) return;
                if ((__instance.IsPlayer && other == overlord) || (other.IsPlayer && __instance == overlord))
                {
                    __result = false;
                }
            }
        }
        //宗主免疫模因负面
        [HarmonyPatch(typeof(GoodwillSituationWorker_MemeCompatibility), nameof(GoodwillSituationWorker_MemeCompatibility.GetNaturalGoodwillOffset))]
        class OverlordNoMemeNegative
        {
            [HarmonyPostfix]
            public static void Postfix(ref int __result, RimWorld.Faction other)
            {
                if (RimWorld.Faction.OfPlayerSilentFail == null) return;
                RimWorld.Faction overlord = RWrd_FactionUtility.GetOverlord(RimWorld.Faction.OfPlayer);
                if (overlord == null) return;
                if (__result < 0 || other == overlord) __result = 0;
            }
        }
        //宗主免疫定居点过近判定
        [HarmonyPatch(typeof(SettlementProximityGoodwillUtility), nameof(SettlementProximityGoodwillUtility.AppendProximityGoodwillOffsets))]
        class OverlordIsNeighborPatch
        {
            [HarmonyPostfix]
            public static void Postfix(List<Pair<Settlement, int>> outOffsets)
            {
                if (RimWorld.Faction.OfPlayerSilentFail == null) return;
                RimWorld.Faction overlord = RWrd_FactionUtility.GetOverlord(RimWorld.Faction.OfPlayer);
                if (overlord == null) return;
                for (int i = 0; i < outOffsets.Count; i++)
                {
                    if (outOffsets[i].First.Faction == overlord) outOffsets.Remove(outOffsets[i]);
                }
            }
        }
        /*[HarmonyPatch(typeof(Precept_Ritual), nameof(Precept_Ritual.GenerateNameRaw))]
        class IdeoRitualNameTracker
        {
            [HarmonyPostfix]
            public static void Postfix(Precept_Ritual __instance)
            {
                string IdeoName = __instance.ideo.name;
                Log.Message($"Now make ritual name for {IdeoName}");
                switch (IdeoName)
                {
                    case "Millennial Throne":
                        Log.Message($"RitualDef: {__instance.def.defName}");
                        break;
                    case "千年帝位":
                        Log.Message($"RitualDef: {__instance.def.defName}");
                        break;
                }
            }
        }*/
        // 文化图标设置追踪器
        [HarmonyPatch(typeof(Ideo), nameof(Ideo.SetIcon))]
        class IdeoIconSetTracker
        {
            [HarmonyPostfix]
            public static void Postfix(Ideo __instance, IdeoIconDef iconDef)
            {
                if (ModsConfig.IdeologyActive && Prefs.DevMode)
                {
                    string IdeoName = __instance.name;
                    if (ModDetector.BaakIsLoaded)
                    {
                        if (IdeoName == RWrd_DefOf.RWrd_Faction_Empire_Baak.ideoName)
                        {
                            Log.Message($"Set Icon Name: {iconDef.defName}");
                        }
                    }
                }
            }
        }
        [HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "ResolveRaidPoints")]
        public static class Patch_IncidentWorker_RaidEnemy_ResolveRaidPoints
        {
            [HarmonyPostfix]
            public static void Postfix(IncidentParms parms)
            {
                if (parms == null || parms.faction == null) return;
                if (parms.faction.def.defName != "RWrd_TribeRough") return;

                float min = parms.faction.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat);
                if (min > 0f && parms.points < min)
                {
                    parms.points = min;
                }
            }
        }
        [HarmonyPatch(typeof(SettlementDefeatUtility), nameof(SettlementDefeatUtility.CheckDefeated))]
        internal static class SettlementDefeatUtility_NonHostilePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Settlement factionBase)
            {
                return factionBase?.Faction == null ||
                       factionBase.Faction == Faction.OfPlayer ||
                       factionBase.Faction.HostileTo(Faction.OfPlayer);
            }
        }
    }
}
