using HarmonyLib;
using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;
using Electromagnetic.Core;
using UnityEngine;
using System.Net.NetworkInformation;
using System.Linq;
using Electromagnetic.Abilities;
using Electromagnetic.Setting;
using System.Reflection;
using Unity.Jobs;
using Electromagnetic.ModExtension;
using System.Security.Cryptography;
using static Verse.DamageWorker;
using RimWorld.Planet;

namespace Electromagnetic.HarmonyPatchs
{
    public partial class Pawn_Patch
    {
        // 特质和Hediff、基因绑定
        [HarmonyPatch(typeof(TraitSet))]
        [HarmonyPatch(nameof(TraitSet.GainTrait))]
        class GainTraitPatch
        {
            [HarmonyPostfix]
            public static void GainTraitPostFix(TraitSet __instance, Trait trait)
            {
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (pawn == null || pawn.health == null)
                {
                    return;
                }
                if (trait.def == RWrd_DefOf.RWrd_Gifted && pawn.RaceProps.Humanlike)
                {
                    if (!pawn.IsHavePowerRoot())
                    {
                        Hediff hediff = HediffMaker.MakeHediff(RWrd_DefOf.Hediff_RWrd_PowerRoot, pawn);
                        pawn.health.AddHediff(hediff);
                    }
                    pawn.TryAddGiftedGene();
                }
            }
        }
        // 特质和基因绑定
        [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
        internal static class Pawn_SpawnSetup_GeneCompat
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn __instance)
            {
                __instance.TryAddGiftedGene();
            }
        }
        // 边缘心理想法
        [HarmonyPatch]
        internal static class RimpsycheThoughtPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (MethodInfo method in typeof(MemoryThoughtHandler).GetMethods(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (method.Name == "TryGainMemory")
                    {
                        yield return method;
                    }
                }
            }

            [HarmonyPostfix]
            public static void Postfix(MemoryThoughtHandler __instance, object[] __args)
            {
                if (!ModDetector.RimpsycheIsLoaded || __args == null || __args.Length == 0) return;

                ThoughtDef def = __args[0] as ThoughtDef;
                if (def == null) return;

                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (pawn == null) return;

                Thought_Memory memory = pawn.needs?.mood?.thoughts?.memories?.Memories?
                    .LastOrDefault(m => m.def == def);
                if (memory == null) return;

                RimpsycheBridge.ProcessThought(pawn, memory);
            }
        }
        // 白家强者没有穷亲戚&&磁场强者没有凡人子嗣
        public class RelationPatch
        {
            // 使用 TargetMethods 代替固定类型和方法名
            public static IEnumerable<MethodBase> TargetMethods()
            {
                // 获取基类方法
                yield return AccessTools.Method(typeof(PawnRelationWorker), nameof(PawnRelationWorker.CreateRelation));

                // 获取所有子类中重写的方法
                foreach (Type subclass in GenTypes.AllSubclassesNonAbstract(typeof(PawnRelationWorker)))
                {
                    MethodInfo method = AccessTools.Method(subclass, nameof(PawnRelationWorker.CreateRelation));
                    if (method != null && method.DeclaringType == subclass)
                    {
                        yield return method;
                    }
                }
            }

            // 使用HashSet提高查找性能
            private static HashSet<PawnKindDef> baakKinds;
            private static HashSet<PawnKindDef> BaakFamily
            {
                get
                {
                    if (baakKinds == null)
                        baakKinds = DefDatabase<PawnKindDef>.AllDefs
                            .Where(k => k.HasModExtension<PawnKindBaseCustom>()
                                     && k.GetModExtension<PawnKindBaseCustom>().familyTag == "Baak")
                            .ToHashSet();
                    return baakKinds;
                }
            }

            private static readonly HashSet<PawnRelationDef> ParentChildRelations = new HashSet<PawnRelationDef>
            {
                PawnRelationDefOf.Parent,
                PawnRelationDefOf.Child
            };

            // 预计算可生成的血缘关系
            private static readonly HashSet<PawnRelationDef> RelationsGeneratableBlood;

            static RelationPatch()
            {
                RelationsGeneratableBlood = DefDatabase<PawnRelationDef>.AllDefs
                    .Where(rel => rel.familyByBloodRelation && rel.generationChanceFactor > 0f)
                    .ToHashSet();
            }

            public static bool CreateRelation_Prefix(PawnRelationWorker __instance, Pawn generated,
                Pawn other, ref PawnGenerationRequest request)
            {
                // 提前返回：如果不是目标关系类型，不干预原逻辑
                if (!RelationsGeneratableBlood.Contains(__instance.def))
                    return true;

                bool isBaakGenerated = BaakFamily.Contains(generated.kindDef);
                bool isBaakOther = BaakFamily.Contains(other.kindDef);

                // 提前返回：双方都不是白家人，不干预
                if (!isBaakGenerated && !isBaakOther)
                    return true;

                if (Prefs.DevMode) Log.Message($"Baak Family Relation Check: {generated.Name} & {other.Name}");

                // 处理亲子关系
                if (ParentChildRelations.Contains(__instance.def))
                    return HandleParentChildRelation(__instance.def, generated, other);

                // 非亲子血缘关系
                return isBaakGenerated && isBaakOther;
            }

            public static void CreateRelation_Postfix(PawnRelationWorker __instance, Pawn generated,
                Pawn other, ref PawnGenerationRequest request)
            {
                PawnRelationDef relation = __instance.def;
                Pawn child = relation == PawnRelationDefOf.Parent ? generated : other;
                Pawn parent = relation == PawnRelationDefOf.Parent ? other : generated;
                if (parent.story.traits.HasTrait(RWrd_DefOf.RWrd_Gifted) & !child.story.traits.HasTrait(RWrd_DefOf.RWrd_Gifted))
                {
                    Hediff root = Tools.MakePowerRoot(RWrd_DefOf.Hediff_RWrd_PowerRoot, child, false, true);
                    child.health.AddHediff(root);
                    child.story.traits.GainTrait(new Trait(RWrd_DefOf.RWrd_Gifted));
                }
            }

            private static bool HandleParentChildRelation(PawnRelationDef relation, Pawn generated,
                Pawn other)
            {
                Pawn child = relation == PawnRelationDefOf.Parent ? generated : other;
                Pawn parent = relation == PawnRelationDefOf.Parent ? other : generated;
                bool childBaak = BaakFamily.Contains(child.kindDef);
                bool parentBaak = BaakFamily.Contains(parent.kindDef);
                if (childBaak && parentBaak) return true;
                if (parentBaak) return child.ageTracker.AgeBiologicalYears < 1;
                if (childBaak) return CheckOtherParentIsBaak(child, parent);
                return true;
            }

            private static bool CheckOtherParentIsBaak(Pawn child, Pawn parent)
            {
                // 获取另一性别父母
                Pawn otherParent = parent.gender == Gender.Male ?
                    child.GetMother() : child.GetFather();
                if (otherParent == null) return false;
                else return BaakFamily.Contains(otherParent.kindDef);
            }
        }
        //看见Gizmo
        [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
        class DevShowGizmoPatch
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
            {
                /*if (!DebugSettings.godMode) return;*/
                if (__instance.IsColonistPlayerControlled || __instance.IsColonyMech || __instance.IsPrisonerOfColony)
                    return;
                if (!__instance.IsHavePowerRoot()) return;
                var root = __instance.GetPowerRoot();
                __result = __result.Concat(root.GetGizmos().Where(g => g != null));
            }
        }
        //磁场强者会飞
        [HarmonyPatch(typeof(Pawn_FlightTracker)), HarmonyPatch("Notify_JobStarted")]
        public static class ForcedFlightPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(Job job, Pawn_FlightTracker __instance, Pawn ___pawn)
            {
                if (job?.def == null) return false;
                if (!___pawn.IsHavePowerRoot()) return true;

                if (___pawn.abilities?.GetAbility(RWrd_DefOf.RWrd_Ability_Flight) is RWrd_PsyCastBase ab)
                {
                    CompAbilityMode_Flight flight = ab.CompOfType<CompAbilityMode_Flight>();
                    if (flight == null) return true;

                    if (flight.ModeId == CompAbilityMode_Flight.ModeNever)
                    {
                        job.flying = false;
                        if (flight.OwnsFlight && __instance.Flying) flight.StartLandingSmooth();
                        return false;
                    }
                    if (flight.ShouldFlyNow && __instance.CanFlyNow)
                    {
                        flight.TryStartFlight();
                        job.flying = true;
                        return false;
                    }

                    job.flying = ___pawn.Flying;
                    return false;
                }
                return true;
            }
        }
        private static readonly FieldInfo FlightStateField =
            AccessTools.Field(typeof(Pawn_FlightTracker), "flightState");
        private static readonly FieldInfo FlightLerpTickField =
            AccessTools.Field(typeof(Pawn_FlightTracker), "lerpTick");

        [HarmonyPatch(typeof(Pawn_FlightTracker), "FlightTick")]
        public static class FlightTransitionSpeedPatch
        {
            [HarmonyPrefix]
            public static void Prefix(Pawn_FlightTracker __instance, Pawn ___pawn)
            {
                if (___pawn == null) return;
                CompAbilityMode_Flight flight = ___pawn.abilities
                    ?.GetAbility(RWrd_DefOf.RWrd_Ability_Flight)
                    ?.CompOfType<CompAbilityMode_Flight>();
                if (flight == null) return;
                if (flight.ModeId != CompAbilityMode_Flight.ModeOnlyForMove) return;

                object state = FlightStateField.GetValue(__instance);
                if (state == null) return;
                string stateName = state.ToString();
                if (stateName != "TakingOff" && stateName != "Landing") return;

                int lerpTick = (int)FlightLerpTickField.GetValue(__instance);
                FlightLerpTickField.SetValue(__instance, lerpTick + 4);
            }
        }
        [HarmonyPatch(typeof(JobGiver_Wander), "TryGiveJob")]
        public static class FlightWanderWaitPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn pawn, ref Job __result)
            {
                if (pawn == null || !pawn.Flying) return true;
                if (pawn.CurJob != null && pawn.CurJob.def == JobDefOf.GotoWander) return true;
                if (pawn.abilities?.GetAbility(RWrd_DefOf.RWrd_Ability_Flight) == null) return true;

                Job wait = JobMaker.MakeJob(JobDefOf.Wait_Wander);
                wait.expiryInterval = 60;
                __result = wait;
                return false;
            }
        }

        [HarmonyPatch(typeof(Pawn_AbilityTracker), nameof(Pawn_AbilityTracker.RemoveAbility))]
        public static class Patch_Pawn_AbilityTracker_RemoveAbility
        {
            [HarmonyPrefix]
            public static void Prefix(Pawn_AbilityTracker __instance, AbilityDef def)
            {
                if (def != RWrd_DefOf.RWrd_Ability_Flight) return;

                Ability ability = __instance.GetAbility(def, false);
                ability?.CompOfType<CompAbilityMode_Flight>()?.ShutdownFlight();
            }
        }
        [HarmonyPatch(typeof(Command_Ability), nameof(Command_Ability.ProcessInput))]
        internal static class Command_Ability_WorldFlyRingPatch
        {
            private static readonly FieldInfo WorldTargeterOnUpdate =
                AccessTools.Field(typeof(WorldTargeter), "onUpdate");

            [HarmonyPostfix]
            private static void Postfix(Command_Ability __instance)
            {
                Ability ability = __instance.Ability;
                if (ability == null ||
                    ability.CompOfType<CompAbilityEffect_WorldTeleportAnomaly>() == null)
                {
                    return;
                }

                WorldTargeter targeter = Find.WorldTargeter;
                if (!targeter.IsTargeting)
                {
                    return;
                }

                Pawn caster = ability.pawn;
                if (caster == null) return;

                WorldTargeterOnUpdate.SetValue(targeter, (Action)delegate
                {
                    if (!targeter.IsTargeting) return;

                    PlanetTile origin = caster.GetCaravan() != null
                        ? caster.GetCaravan().Tile
                        : caster.Map.Tile;

                    PlanetLayer selected = Find.WorldSelector.SelectedLayer;
                    if (selected == null)
                    {
                        selected = origin.Layer;
                    }

                    PlanetTile center = selected == origin.Layer
                        ? origin
                        : selected.GetClosestTile_NewTemp(origin);

                    int range = caster.GetPowerRoot().energy.AvailableLevel;
                    if (selected != origin.Layer)
                    {
                        range = Mathf.Max(
                            1,
                            Mathf.FloorToInt(
                                range / Mathf.Max(1f, selected.Def.rangeDistanceFactor)));
                    }

                    GenDraw.DrawWorldRadiusRing(center, range);
                });
            }
        }
        //自动记录损毁衣物
        [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.Notify_ApparelRemoved))]
        public static class Pawn_ApparelTracker_Notify_ApparelRemoved_Patch
        {
            public static void Postfix(Pawn_ApparelTracker __instance, Apparel apparel)
            {
                Pawn pawn = __instance?.pawn;
                if (pawn == null || pawn.Dead || pawn.Destroyed) return;
                if (apparel == null || !apparel.Destroyed) return;
                Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
                if (root == null) return;
                root.GetComp<HediffComp_ApparelRestock>()?.TryRecord(apparel);
            }
        }
        //磁场强者不会走光
        [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
        public static class WargodApparelProtectionPatch
        {
            [HarmonyPrefix]
            public static void Prefix(Thing __instance, ref DamageInfo dinfo)
            {
                Apparel apparel = __instance as Apparel;
                if (apparel == null || apparel.Destroyed) return;
                float hitPoints = apparel.HitPoints;
                if (hitPoints <= 0f) return;
                if (dinfo.Amount > hitPoints || dinfo.Amount == int.MinValue) dinfo.SetAmount(hitPoints);
                if (dinfo.Amount <= 0f) return;

                Pawn wearer = apparel.Wearer;
                if (wearer == null || wearer.Dead || !wearer.IsHavePowerRoot()) return;

                Hediff_RWrd_PowerRoot root = wearer.GetPowerRoot();
                if (root == null || root.energy == null || !root.protectApparel) return;
                float damage = Mathf.Min(dinfo.Amount, apparel.HitPoints);
                if (damage <= 0f) return;
                int cost = Mathf.CeilToInt(damage / 100f);
                if (cost <= 0 || root.energy.energy < cost) return;

                root.energy.SetEnergy(-cost);
                dinfo.SetAmount(0f);
            }
        }
        //磁场力量遗传（原版）
        [HarmonyPatch(typeof(QuestManager))]
        [HarmonyPatch("Notify_PawnBorn")]
        public static class Patch_QuestManager_Notify_PawnBorn
        {
            [HarmonyPrefix]
            public static void Prefix(Thing baby, Thing birther, Pawn mother, Pawn father)
            {
                if (baby is Pawn babyPawn)
                {
                    if (babyPawn.UseBiotechGeneInheritance())
                    {
                        return;
                    }
                    bool hasRootParent = (mother != null && mother.IsHavePowerRoot() == true) ||
                                         (father != null && father.IsHavePowerRoot() == true);

                    if (hasRootParent)
                    {
                        Hediff root = Tools.MakePowerRoot(RWrd_DefOf.Hediff_RWrd_PowerRoot, babyPawn, false, true);
                        babyPawn.health.AddHediff(root);
                        if (!babyPawn.story.traits.HasTrait(RWrd_DefOf.RWrd_Gifted)) babyPawn.story.traits.GainTrait(new Trait(RWrd_DefOf.RWrd_Gifted));
                    }
                }
            }
        }
        //磁场力量遗传（基因）
        public static class PregnancyUtility_GetInheritedGenes_Patch
        {
            public static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(PregnancyUtility), "GetInheritedGenes",
                    new[] { typeof(Pawn), typeof(Pawn), typeof(bool).MakeByRefType() });
            }
            public static void Postfix(Pawn father, Pawn mother, ref List<GeneDef> __result)
            {
                if (RWrd_DefOf.RWrd_Gene_Gifted == null)
                {
                    return;
                }
                if (__result == null)
                {
                    __result = new List<GeneDef>();
                }
                if (__result.Contains(RWrd_DefOf.RWrd_Gene_Gifted))
                {
                    return;
                }
                if ((father != null && father.HasGiftedGene())
                    || (mother != null && mother.HasGiftedGene()))
                {
                    __result.Add(RWrd_DefOf.RWrd_Gene_Gifted);
                }
            }
            private static bool applied;

            public static bool IsApplied
            {
                get { return applied; }
            }

            public static bool TryApply(Harmony harmony)
            {
                if (applied)
                {
                    return true;
                }

                MethodBase target = TargetMethod();
                if (target == null)
                {
                    return false;
                }

                harmony.Patch(target,
                    postfix: new HarmonyMethod(
                        typeof(PregnancyUtility_GetInheritedGenes_Patch),
                        nameof(Postfix)));

                applied = true;
                return true;
            }
        }
        private static readonly string[] NoTitleNamers =
        {
            "NamerPersonWarlord",
            "NamerPersonWarlordFemale",
            "NamerPersonBaak",
            "NamerPersonBaakFemale"
        };

        private static readonly string[] LocalTribeWargodNamers =
        {
            "NamerPersonWargod",
            "NamerPersonWargodFemale"
        };

        private static readonly string[] AllCustomNamers =
        {
            "NamerPersonWarlord",
            "NamerPersonWarlordFemale",
            "NamerPersonBaak",
            "NamerPersonBaakFemale",
            "NamerPersonWargod",
            "NamerPersonWargodFemale",
            "NamerPersonBaakWargod",
            "NamerPersonBaakWargodFemale"
        };

        private static readonly string[] FactionNameSuffixes =
        {
            "部落",
            "部族",
            "联盟",
            "联邦",
            "同盟",
            "族"
        };
        /// <summary>
        /// 是命名器吗
        /// </summary>
        /// <param name="namer"></param>
        /// <param name="names"></param>
        /// <returns></returns>
        private static bool IsNamer(RulePackDef namer, string[] names)
        {
            return namer != null && Array.IndexOf(names, namer.defName) >= 0;
        }
        /// <summary>
        /// 没有头衔吗
        /// </summary>
        /// <param name="kind"></param>
        /// <returns></returns>
        private static bool IsNoTitleKind(PawnKindDef kind)
        {
            return kind != null
                && (IsNamer(kind.nameMaker, NoTitleNamers)
                    || IsNamer(kind.nameMakerFemale, NoTitleNamers));
        }
        /// <summary>
        /// 是本地部族武神吗
        /// </summary>
        /// <param name="kind"></param>
        /// <returns></returns>
        private static bool IsLocalTribeWargodKind(PawnKindDef kind)
        {
            return kind != null
                && (IsNamer(kind.nameMaker, LocalTribeWargodNamers)
                    || IsNamer(kind.nameMakerFemale, LocalTribeWargodNamers));
        }
        /// <summary>
        /// 是本模组的命名器吗
        /// </summary>
        /// <param name="namer"></param>
        /// <returns></returns>
        public static bool IsCustomNamer(RulePackDef namer)
        {
            return namer != null && Array.IndexOf(AllCustomNamers, namer.defName) >= 0;
        }
        /// <summary>
        /// 修正小人名字
        /// </summary>
        /// <param name="pawn"></param>
        public static void FixPawnName(Pawn pawn)
        {
            if (pawn == null || !IsNoTitleKind(pawn.kindDef))
            {
                return;
            }

            NameTriple name = pawn.Name as NameTriple;
            if (name == null || name.NickSet || name.First.NullOrEmpty())
            {
                return;
            }

            pawn.Name = new NameTriple(name.First, name.First, name.Last);
        }
        /// <summary>
        /// 获取部族领袖称号
        /// </summary>
        /// <param name="factionName"></param>
        /// <returns></returns>
        public static string LeaderNickFromFaction(string factionName)
        {
            if (factionName.NullOrEmpty())
            {
                return null;
            }

            string name = factionName.Trim();
            for (int i = 0; i < FactionNameSuffixes.Length; i++)
            {
                string suffix = FactionNameSuffixes[i];
                if (name.EndsWith(suffix, StringComparison.Ordinal) && name.Length > suffix.Length)
                {
                    return name.Substring(0, name.Length - suffix.Length).Trim();
                }
            }

            int space = name.LastIndexOf(' ');
            if (space > 0)
            {
                return name.Substring(0, space).Trim();
            }

            return name;
        }
        /// <summary>
        /// 修正领袖名字
        /// </summary>
        /// <param name="faction"></param>
        public static void FixLeaderName(RimWorld.Faction faction)
        {
            if (faction == null || faction.leader == null)
            {
                return;
            }

            Pawn leader = faction.leader;
            if (!IsLocalTribeWargodKind(leader.kindDef))
            {
                return;
            }

            NameTriple name = leader.Name as NameTriple;
            if (name == null)
            {
                return;
            }

            string nick = LeaderNickFromFaction(faction.Name);
            if (nick.NullOrEmpty() || nick == name.Nick)
            {
                return;
            }

            leader.Name = new NameTriple(name.First, nick, name.Last);
        }
        [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn),
        new Type[] { typeof(PawnGenerationRequest) })]
        internal static class PawnGenerator_GeneratePawn_NoTitleNamePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn __result)
            {
                Pawn_Patch.FixPawnName(__result);
            }
        }
        [HarmonyPatch(typeof(PawnBioAndNameGenerator), "TryGiveSolidBioTo")]
        internal static class PawnBioAndNameGenerator_TryGiveSolidBioTo_CustomNamerPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Pawn pawn)
            {
                if (pawn == null || pawn.kindDef == null)
                {
                    return true;
                }
                return !Pawn_Patch.IsCustomNamer(pawn.kindDef.GetNameMaker(pawn.gender));
            }
        }
        [HarmonyPatch(typeof(RimWorld.Faction), nameof(RimWorld.Faction.TryGenerateNewLeader))]
        internal static class Faction_TryGenerateNewLeader_WargodNamePatch
        {
            [HarmonyPostfix]
            private static void Postfix(RimWorld.Faction __instance, bool __result)
            {
                if (__result)
                {
                    Pawn_Patch.FixLeaderName(__instance);
                }
            }
        }
    }
}
