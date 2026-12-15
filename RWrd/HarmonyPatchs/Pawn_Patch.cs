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
    public class Pawn_Patch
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
        //近战中穿插使用技能
        [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.JobTrackerTick))]
        class AIUseAbilityInsteadOfMeleePatch
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn_JobTracker __instance)
            {
                if (Find.TickManager.TicksGame % 45 != 0) return;
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (pawn == null || !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.abilities == null) return;
                if (pawn.Faction != null && pawn.Faction.IsPlayer) return;
                if (!pawn.IsHavePowerRoot()) return;

                Job cur = pawn.CurJob;
                if (cur == null) return;
                if (cur.def != JobDefOf.AttackMelee && cur.def != JobDefOf.AttackStatic) return;

                Pawn target = cur.targetA.Thing as Pawn;
                if (target == null || target.Destroyed || target.Dead || !target.HostileTo(pawn)) return;

                if (WargodDeathUtility.HasDyingHediff(pawn)) return;

                if (pawn.NeedsRWrdSelfHeal())
                {
                    Ability heal = pawn.GetRWrdSelfHealAbility();
                    if (heal != null)
                    {
                        Job healJob = heal.GetJob(new LocalTargetInfo(pawn), new LocalTargetInfo(pawn));
                        if (healJob != null)
                        {
                            pawn.jobs.EndCurrentJob(JobCondition.Succeeded, startNewJob: false);
                            pawn.jobs.TryTakeOrderedJob(healJob, JobTag.Misc);
                            return;
                        }
                    }
                }

                Ability pick = null;
                foreach (Ability a in pawn.abilities.AICastableAbilities(target, offensive: true))
                {
                    if (a.verb.CanHitTarget(target) && a.CanApplyOn((LocalTargetInfo)target))
                    {
                        pick = a;
                        break;
                    }
                }
                if (pick == null) return;

                pawn.jobs.EndCurrentJob(JobCondition.Succeeded, startNewJob: false);
                pawn.jobs.TryTakeOrderedJob(pick.GetJob(target, target), JobTag.Misc);
            }
        }
        // 细胞重组AI使用patch
        [HarmonyPatch(typeof(JobGiver_AIFightEnemy), "TryGiveJob")]
        class AICellRecombinationPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn pawn, ref Job __result)
            {
                if (WargodDeathUtility.HasDyingHediff(pawn))
                {
                    __result = null;
                    return false;
                }
                if (!pawn.NeedsRWrdSelfHeal()) return true;

                Ability heal = pawn.GetRWrdSelfHealAbility();
                if (heal == null) return true;

                Job job = heal.GetJob(new LocalTargetInfo(pawn), new LocalTargetInfo(pawn));
                if (job == null) return true;

                __result = job;
                return false;
            }
        }
        // 友军AI使用细胞重组自愈
        [HarmonyPatch(typeof(JobGiver_SelfTend))]
        [HarmonyPatch("TryGiveJob")]
        class JobGiver_SelfTend_TryGiveJob_Patch
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn pawn, ref Job __result)
            {
                if (pawn == null || !pawn.NeedsRWrdSelfHeal()) return;
                if (pawn.Faction == Faction.OfPlayer || pawn.IsColonistPlayerControlled) return;

                Job job = pawn.TryMakeRWrdSelfHealJob();
                if (job != null) __result = job;
            }
        }
        /*[HarmonyPatch(typeof(JobGiver_AIFightEnemy), nameof(JobGiver_AIFightEnemy.GetAbilityJob))]
        class AIBugTest
        {
            public static void Postfix(Pawn pawn, Thing enemyTarget, Job __result)
            {
                if (__result == null) return;
                if (pawn == null) return; if (enemyTarget == null) return;
                if (!pawn.IsHavePowerRoot()) return;
                Ability a = __result.ability;
                if (a == null) return;
                Log.Message($"{pawn}: canCast={a.CanCast} canApply={(a.def.HasAreaOfEffect ? true : a.CanApplyOn((LocalTargetInfo)enemyTarget))} " +
            $"canHit={a.verb.CanHitTarget(enemyTarget)} canReach={pawn.CanReach(enemyTarget, PathEndMode.Touch, Danger.Deadly)} " +
            $"job={(a.def.jobDef != null ? a.def.jobDef.defName : "no JobDef")} warmup={a.def.verbProperties.warmupTime}");
            }
        }*/
        //电弧激发补丁
        [HarmonyPatch(typeof(Projectile), "Impact")]
        class LightningBoltPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(Projectile __instance, bool blockedByShield = false)
            {
                if (__instance is TeslaProjectile)
                {
                    if (!blockedByShield && __instance.def.projectile.landedEffecter != null)
                    {
                        __instance.def.projectile.landedEffecter.Spawn(__instance.ExactPosition.ToIntVec3(), __instance.Map, 1f).Cleanup();
                    }
                    __instance.Destroy(DestroyMode.Vanish);
                    return false;
                }
                return true;
            }
        }
        // Pawn伤害patch
        [HarmonyPatch(typeof(Verb_MeleeAttackDamage))]
        [HarmonyPatch("DamageInfosToApply")]
        class DamagePatch
        {
            [HarmonyPrefix]
            public static bool DamageInfosToApply_Prefix(Verb_MeleeAttackDamage __instance, LocalTargetInfo target, ref IEnumerable<DamageInfo> __result)
            {
                try
                {
                    if (__instance.CasterIsPawn && __instance.CasterPawn != null)
                    {
                        Pawn casterPawn = __instance.CasterPawn;

                        Hediff_RWrd_PowerRoot root = casterPawn.GetPowerRoot();
                        if (root != null)
                        {
                            int acr = root.energy.AvailableCompleteRealm();
                            int pff = root.energy.PowerFlowFactor(true);
                            float cr = root.energy.completerealm;
                            /*Log.Message($"[RWrdDamage] enter {casterPawn.LabelShortCap} verb={__instance.GetType().Name} casterIsPawn={__instance.CasterIsPawn}");
                            Log.Message($"[RWrdDamage] acr={acr} pff={pff} level={level} powerflow={root.energy.powerflow} heart={casterPawn.GetHeartHealthPercent():P0} cr={root.energy.completerealm}");*/
                            if (root.energy.Multiplier >= 1)
                            {
                                float num = __instance.verbProps.meleeDamageBaseAmount;
                                bool useNormalTool = false;
                                Tool tool = null;
                                if (casterPawn.Tools.Contains(__instance.tool))
                                {
                                    num = __instance.verbProps.AdjustedMeleeDamageAmount(__instance, __instance.CasterPawn);
                                }
                                else
                                {
                                    useNormalTool = true;
                                    int randomNum = UnityEngine.Random.Range(0, 2);
                                    tool = casterPawn.Tools[Math.Min(randomNum, casterPawn.Tools.Count - 1)];
                                    /*Log.Message($"Random tool: {tool}");*/
                                    num = __instance.verbProps.AdjustedMeleeDamageAmount(tool, casterPawn, __instance.EquipmentSource, __instance.HediffCompSource);
                                }
                                /*string toolTxt = __instance.tool != null ? __instance.tool.label : "null";
                                string equipmentTxt = __instance.EquipmentSource != null ? __instance.EquipmentSource.def.defName : "null";
                                string hediffCompSourceTxt = __instance.HediffCompSource != null ? __instance.HediffCompSource.Def.defName : "null";
                                Log.Message($"Default melee damage: {num}, Tool: {toolTxt}, Equipment: {equipmentTxt}, HediffCompSource: {hediffCompSourceTxt}");*/
                                float armorPenetration = __instance.verbProps.AdjustedArmorPenetration(__instance, __instance.CasterPawn);
                                armorPenetration += cr * 4;
                                num = Rand.Range(num * 0.8f, num * 1.2f);
                                bool socialFight = casterPawn.MentalStateDef == MentalStateDefOf.SocialFighting;
                                bool noFightDeath = socialFight && root.noFightDeath == true;
                                if (!noFightDeath) num = Tools.FinalDamage(root, num);
                                if (useNormalTool && !RWrdSettings.DisabledWeaponDestruction)
                                {
                                    num += tool.AdjustedBaseMeleeDamageAmount(__instance.EquipmentSource, __instance.verbProps.meleeDamageDef);
                                    int hpDown = Mathf.CeilToInt(root.energy.Multiplier);
                                    __instance.EquipmentSource?.TakeDamage(new DamageInfo(DamageDefOf.Crush, hpDown, armorPenetration, -1, casterPawn));
                                }
                                /*Log.Message($"EM melee damage: {num}");*/
                                num *= root.energy.outputPower;
                                bool ReachLimit = root.energy.level == root.energy.LevelMax && root.energy.exp == root.energy.MaxExp;
                                if (target.Thing is Pawn && !ReachLimit)
                                {
                                    root.pendingMeleeExp = true;
                                    root.pendingMeleeExpTick = Find.TickManager.TicksGame;
                                }

                                Need need = casterPawn.needs.TryGetNeed<Need_Training>();
                                if (need != null) need.CurLevel += 0.001f;

                                List<DamageInfo> damageInfos = new List<DamageInfo>();
                                DamageDef def = __instance.verbProps.meleeDamageDef;
                                ThingDef source = __instance.EquipmentSource != null ? __instance.EquipmentSource.def : casterPawn.def;
                                QualityCategory weaponQuality = QualityCategory.Normal;
                                if (__instance.EquipmentSource != null) __instance.EquipmentSource.TryGetQuality(out weaponQuality);
                                BodyPartGroupDef bodyPartGroupDef = __instance.verbProps.AdjustedLinkedBodyPartsGroup(__instance.tool);
                                HediffDef hediffDef = __instance.HediffCompSource != null ? __instance.HediffCompSource.Def : null;
                                Vector3 direction = (target.Thing.Position - casterPawn.Position).ToVector3();
                                DamageInfo damageInfo = new DamageInfo(def, num, armorPenetration, -1f, casterPawn, null, source, DamageInfo.SourceCategory.ThingOrUnknown, null, false, true, QualityCategory.Normal, true);
                                damageInfo.SetBodyRegion(BodyPartHeight.Undefined, BodyPartDepth.Outside);
                                damageInfo.SetWeaponBodyPartGroup(bodyPartGroupDef);
                                damageInfo.SetWeaponHediff(hediffDef);
                                damageInfo.SetAngle(direction);
                                damageInfo.SetTool(__instance.tool);
                                damageInfo.SetWeaponQuality(weaponQuality);
                                damageInfos.Add(damageInfo);

                                float radius = 0.7f + (float)Math.Ceiling(root.energy.AvailableLevel / 20f) * 0.5f;
                                if (root.energy.IsUltimate)
                                {
                                    radius += 1.8f;
                                }
                                List<Thing> list = new List<Thing>
                                {
                                    target.Thing
                                };
                                foreach (Pawn pawn2 in casterPawn.MapHeld.mapPawns.AllPawns)
                                {
                                    bool flag = Tools.NotMyEnemy(casterPawn, pawn2);
                                    if (flag)
                                    {
                                        list.Add(pawn2);
                                    }
                                }
                                radius *= RWrdSettings.WaveRangeFactor * root.energy.waveRange;
                                radius = Math.Min(radius, 56);
                                int waveDamage = (int)Math.Floor((root.energy.DamageImmunityThreshold - 5) * root.energy.wavePower);
                                if (radius > 1f && RWrdSettings.PowerfulEnergyWave && root.energy.personalEnergyWave && !socialFight)
                                {
                                    GenExplosion.DoExplosion(target.Thing.PositionHeld, target.Thing.MapHeld, radius, RWrd_DefOf.RWrd_PowerfulWave, casterPawn, waveDamage, 0, null, null, null, null, null, 0, 1, null, null, 0, false, null, 0, 1, 0, false, null, list, null, RWrdSettings.DoVisualWaveEffect, 1, 0, false, null, 0);
                                }

                                if (__instance.tool != null && __instance.tool.extraMeleeDamages != null)
                                {
                                    foreach (ExtraDamage extraDamage in __instance.tool.extraMeleeDamages)
                                    {
                                        if (Rand.Chance(extraDamage.chance))
                                        {
                                            float extraDamageAmount = Rand.Range(extraDamage.amount * 0.8f, extraDamage.amount * 1.2f);
                                            DamageInfo extraDamageInfo = new DamageInfo(extraDamage.def, extraDamageAmount, extraDamage.AdjustedArmorPenetration(__instance, __instance.CasterPawn), -1f, casterPawn, null, source, DamageInfo.SourceCategory.ThingOrUnknown, null, true, true, QualityCategory.Normal, true);
                                            extraDamageInfo.SetBodyRegion(BodyPartHeight.Undefined, BodyPartDepth.Outside);
                                            damageInfo.SetWeaponBodyPartGroup(bodyPartGroupDef);
                                            damageInfo.SetWeaponHediff(hediffDef);
                                            damageInfo.SetAngle(direction);
                                            damageInfos.Add(extraDamageInfo);
                                        }
                                    }
                                }
                                bool surpriseAttack = Traverse.Create(__instance).Field("surpriseAttack").GetValue<bool>();
                                if (surpriseAttack)
                                {
                                    IEnumerable<ExtraDamage> surpriseDamages = __instance.verbProps.surpriseAttack?.extraMeleeDamages ?? Enumerable.Empty<ExtraDamage>();
                                    surpriseDamages = surpriseDamages.Concat(__instance.tool?.surpriseAttack?.extraMeleeDamages ?? Enumerable.Empty<ExtraDamage>());

                                    foreach (ExtraDamage extraDamage in surpriseDamages)
                                    {
                                        int surpriseDamageAmount = GenMath.RoundRandom(extraDamage.AdjustedDamageAmount(__instance, __instance.CasterPawn));
                                        DamageInfo surpriseDamageInfo = new DamageInfo(extraDamage.def, surpriseDamageAmount, extraDamage.AdjustedArmorPenetration(__instance, __instance.CasterPawn), -1f, casterPawn, null, source, DamageInfo.SourceCategory.ThingOrUnknown, null, true, true, QualityCategory.Normal, true);
                                        surpriseDamageInfo.SetBodyRegion(BodyPartHeight.Undefined, BodyPartDepth.Outside);
                                        surpriseDamageInfo.SetWeaponBodyPartGroup(bodyPartGroupDef);
                                        surpriseDamageInfo.SetWeaponHediff(hediffDef);
                                        surpriseDamageInfo.SetAngle(direction);
                                        damageInfos.Add(surpriseDamageInfo);
                                    }
                                }


                                __result = damageInfos;
                                return false;
                            }
                        }

                    }
                }
                catch (Exception ex)
                {
                    Log.Error($"Exception in Patch_Verb_MeleeAttackDamage: {ex}");
                }

                return true;
            }
        }
        //近战经验补丁
        [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
        static class Thing_TakeDamage_CombatThreatPatch
        {
            private static bool UseOriginalForWindow = false;

            [HarmonyPrefix]
            [HarmonyPriority(1000)]
            public static void Prefix(DamageInfo dinfo, out float __state)
            {
                __state = dinfo.Amount;
            }

            [HarmonyPostfix]
            public static void Postfix(Thing __instance, DamageInfo dinfo,
                DamageResult __result, float __state)
            {
                Pawn victim = __instance as Pawn;
                Pawn attacker = dinfo.Instigator as Pawn;
                if (victim == null || attacker == null || victim == attacker) return;
                bool a = attacker.GetPowerRoot() != null;
                bool v = victim.GetPowerRoot() != null;
                if (!a && !v) return;
                float actual = __result == null ? -1f : __result.totalDamageDealt;
                float pre = UseOriginalForWindow ? __state : dinfo.Amount;
                /*if (Prefs.DevMode)
                    Log.Message($"[RWrdXP] HIT t={Find.TickManager.TicksGame} {attacker.ThingID}->{victim.ThingID} roots={a}/{v} hostile={victim.HostileTo(attacker)}/{attacker.HostileTo(victim)} raw={__state} post={dinfo.Amount} used={pre} actual={actual}");
                */
                if (__result == null) return;
                if (a) CombatThreat.RecordPlayerHit(attacker, victim, dinfo.Amount, actual, pre);
                if (v) CombatThreat.RecordIncomingHit(victim, attacker, dinfo.Amount, actual, pre);
            }
        }
        public static List<string> shellParts = new List<string>()
        {
            "Skull",
            "Ribcage"
        };
        //部位血量加成
        [HarmonyPatch(typeof(BodyPartDef))]
        [HarmonyPatch(nameof(BodyPartDef.GetMaxHealth))]
        class Patch3
        {
            [HarmonyPostfix]
            public static void BodyPartFix(BodyPartDef __instance, Pawn pawn, ref float __result)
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
                        if (shellParts.Contains(__instance.defName)) __result *= 10;
                        if (__instance.defName == "Heart") __result *= 5;
                    }
                    /*__result = Tools.IntRestrict(__result);*/
                }
            }
        }
        [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
        [HarmonyPriority(900)]
        public static class Thing_TakeDamage_WargodHitPart
        {
            [System.ThreadStatic]
            private static System.Collections.Generic.Stack<(Pawn attacker, Pawn victim, bool allowed)> hits;

            [HarmonyPrefix]
            public static void Prefix(Thing __instance, ref DamageInfo dinfo, out bool __state)
            {
                __state = false;
                Pawn victim = __instance as Pawn;
                Pawn attacker = dinfo.Instigator as Pawn;
                if (victim == null || attacker == null) return;
                bool allowed = Tools.CanUseHitPartSystem(attacker, victim);
                hits ??= new System.Collections.Generic.Stack<(Pawn attacker, Pawn victim, bool allowed)>();
                hits.Push((attacker, victim, allowed));
                __state = true;
                if (!allowed || dinfo.HitPart != null) return;
                BodyPartRecord part = Tools.SelectHitPart(attacker, victim);
                if (part != null) dinfo.SetHitPart(part);
            }

            public static bool AllowedForImpact(Pawn attacker, Pawn victim)
            {
                if (hits != null && hits.Count > 0)
                {
                    var hit = hits.Peek();
                    if (hit.attacker == attacker && hit.victim == victim) return hit.allowed;
                }
                return Tools.CanUseHitPartSystem(attacker, victim);
            }

            [HarmonyFinalizer]
            public static void Finalizer(bool __state)
            {
                if (__state) hits.Pop();
            }
        }
        [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.PostApplyDamage))]
        public static class Pawn_HealthTracker_PostApplyDamage_WargodImpact
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn_HealthTracker __instance, DamageInfo dinfo, float totalDamageDealt)
            {
                Pawn victim = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                Pawn attacker = dinfo.Instigator as Pawn;
                if (victim == null || victim.Dead || attacker == null) return;
                if (!Thing_TakeDamage_WargodHitPart.AllowedForImpact(attacker, victim)) return;

                BodyPartRecord shell = dinfo.HitPart;
                BodyPartRecord vital = Tools.GetImpactVital(victim, shell, out float ratio);
                if (vital == null || Tools.IsPartDestroyed(victim, vital)) return;

                float impact = totalDamageDealt * ratio;
                if (impact <= 0f) return;
                Tools.ApplyTrueDamage(victim, vital, impact, dinfo.Def, attacker);
            }
        }
        //部位血量超过 int 上限时绕开 RoundToInt
        [HarmonyPatch(typeof(HediffSet))]
        [HarmonyPatch(nameof(HediffSet.GetPartHealth))]
        class Patch4
        {
            [HarmonyPrefix]
            public static bool GetPartHealthFloat(HediffSet __instance,
                BodyPartRecord part, ref float __result)
            {
                if (__instance == null || part == null)
                {
                    return true;
                }
                Pawn pawn = __instance.pawn;
                if (pawn == null || !pawn.IsHavePowerRoot())
                {
                    return true;
                }
                float maxHealth = part.def.GetMaxHealth(pawn);
                if (maxHealth <= 2147483000f)
                {
                    return true;
                }
                float num = maxHealth;
                List<Hediff> hediffs = __instance.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    Hediff hediff = hediffs[i];
                    if (hediff is Hediff_MissingPart && hediff.Part == part)
                    {
                        __result = 0f;
                        return false;
                    }
                    Hediff_Injury injury = hediff as Hediff_Injury;
                    if (injury != null && injury.Part == part)
                    {
                        num = injury.destroysBodyParts
                            ? num - injury.Severity
                            : Mathf.Max(num - injury.Severity, 1f);
                    }
                }
                num = Mathf.Max(num, 0f);
                if (!part.def.destroyableByDamage)
                {
                    num = Mathf.Max(num, 1f);
                }
                __result = num;
                return false;
            }
        }
        //属性加成
        [HarmonyPatch(typeof(StatExtension))]
        [HarmonyPatch(nameof(StatExtension.GetStatValue))]
        class PawnStatPatch
        {
            [HarmonyPostfix]
            public static void StatFix(Thing thing, StatDef stat, ref float __result)
            {
                if (thing.GetType() != typeof(Pawn)) return;
                Pawn pawn = thing as Pawn;

                bool IsMeleeDodgeChance = stat.ToString() == nameof(StatDefOf.MeleeDodgeChance);
                if (IsMeleeDodgeChance)
                {
                    Pawn attacker = CombatHitContext.Attacker;
                    Pawn defender = CombatHitContext.Defender;
                    if (attacker != null && defender == pawn)
                    {
                        float challenge = CombatThreat.GetChallenge(attacker, defender);
                        if (challenge < 0.5f)
                        {
                            __result = 0f;
                        }
                        else if (challenge < 1f)
                        {
                            __result *= (challenge - 0.5f) / 0.5f;
                        }
                    }
                }

                if (!pawn.IsHavePowerRoot()) return;

                Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
                bool IsSharpAR = stat.ToString() == nameof(StatDefOf.ArmorRating_Sharp);
                bool IsBluntAR = stat.ToString() == nameof(StatDefOf.ArmorRating_Blunt);
                bool IsHeatAR = stat.ToString() == nameof(StatDefOf.ArmorRating_Heat);
                bool IsMeleeCooldownFactor = stat.ToString() == nameof(StatDefOf.MeleeCooldownFactor);
                bool socialFight = pawn.MentalStateDef == MentalStateDefOf.SocialFighting;
                bool IsIncomingDamageFactor = stat.ToString() == nameof(StatDefOf.IncomingDamageFactor);

                if (IsSharpAR || IsBluntAR || IsHeatAR)
                {
                    float cr = root.energy.completerealm;
                    __result += cr * 4;
                }
                if (IsMeleeDodgeChance)
                {
                    __result = Math.Min(__result, 0.85f);
                }
                if (IsMeleeCooldownFactor && !socialFight)
                {
                    int lf = root.energy.AvailableLevel + root.energy.FinalLevelOffset + 1;
                    __result += -lf * 0.01f;
                    __result = Math.Max(__result, 0.05f);
                }
                if (IsIncomingDamageFactor)
                {
                    __result = Math.Max(__result, 0.01f);
                }
            }
        }
        //强者不死
        [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
        [HarmonyPriority(900)]
        public static class Pawn_Kill_WargodDeath
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn __instance, DamageInfo? dinfo)
            {
                return !WargodDeathUtility.TryBlockKill(__instance, dinfo);
            }
            [HarmonyPostfix]
            public static void Postfix(Pawn __instance)
            {
                if (__instance != null && __instance.Dead)
                {
                    WargodDeathUtility.RemoveDyingHediff(__instance);
                }
            }
        }
        //强者不毁
        [HarmonyPatch(typeof(Pawn), nameof(Pawn.Destroy))]
        [HarmonyPriority(900)]
        public static class Pawn_Destroy_WargodDeath
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn __instance)
            {
                return !WargodDeathUtility.TryBlockDestroy(__instance);
            }
            [HarmonyPostfix]
            public static void Postfix(Pawn __instance)
            {
                WargodDeathUtility.RemoveDyingHediff(__instance);
            }
        }
        //强者不卡于复活
        [HarmonyPatch(typeof(ResurrectionUtility), nameof(ResurrectionUtility.TryResurrect))]
        public static class ResurrectionUtility_TryResurrect_WargodDying
        {
            [HarmonyPostfix]
            public static void Postfix(Pawn pawn, bool __result)
            {
                if (__result) WargodDeathUtility.RemoveDyingHediff(pawn);
            }
        }
        private static bool HasDeathProtection(Pawn pawn)
        {
            return WargodDeathUtility.HasDefianceHediff(pawn)
                || WargodDeathUtility.HasDyingHediff(pawn);
        }
        //强者清醒离世
        [HarmonyPatch(typeof(PawnCapacityUtility), nameof(PawnCapacityUtility.CalculateTagEfficiency))]
        public static class PawnCapacityUtility_CalculateTagEfficiency
        {
            [HarmonyPostfix]
            public static void Postfix(HediffSet diffSet, BodyPartTagDef tag, ref float __result)
            {
                Pawn pawn = diffSet?.pawn;
                if (pawn == null || !HasDeathProtection(pawn)) return;
                if (tag == BodyPartTagDefOf.ConsciousnessSource
                    || tag == BodyPartTagDefOf.BloodPumpingSource)
                {
                    __result = Mathf.Max(__result, 0.01f);
                }
            }
        }

        /*[HarmonyPatch(typeof(PawnCapacityWorker_Consciousness), nameof(PawnCapacityWorker_Consciousness.CalculateCapacityLevel))]
        public static class PawnCapacityWorker_Consciousness_CalculateCapacityLevel
        {
            [HarmonyPostfix]
            public static void Postfix(HediffSet diffSet, ref float __result)
            {
                Pawn pawn = diffSet?.pawn;
                if (pawn != null && HasDeathProtection(pawn))
                {
                    __result = Mathf.Max(__result, 1f);
                }
            }
        }

        [HarmonyPatch(typeof(PawnCapacityWorker_BloodPumping), nameof(PawnCapacityWorker_BloodPumping.CalculateCapacityLevel))]
        public static class PawnCapacityWorker_BloodPumping_CalculateCapacityLevel
        {
            [HarmonyPostfix]
            public static void Postfix(HediffSet diffSet, ref float __result)
            {
                Pawn pawn = diffSet?.pawn;
                if (pawn != null && HasDeathProtection(pawn))
                {
                    __result = Mathf.Max(__result, 1f);
                }
            }
        }*/
        //强者碎片
        [HarmonyPatch(typeof(Pawn), "Kill")]
        public class PowerfulPersonFragments
        {
            [HarmonyPrefix]
            public static void Prefix(DamageInfo? dinfo, Pawn __instance, ref (Map map, IntVec3 pos) __state)
            {
                __state = (__instance.Map, __instance.Position);
            }

            [HarmonyPostfix]
            public static void Postfix(DamageInfo? dinfo, Pawn __instance, (Map map, IntVec3 pos) __state)
            {
                if (!RWrdSettings.PowerfulPersonFragments) return;
                if (__instance == null || !__instance.Dead) return;
                if (__state.map == null || __instance == null || !__instance.IsHavePowerRoot()) return;
                Hediff_RWrd_PowerRoot root = __instance.GetPowerRoot();
                if (root == null || root.energy == null || root.energy.level < 15) return;

                Tools.SpawnFragment(__state.map, __state.pos.ToVector3Shifted());
                Tools.SpawnFragment(__state.map, __state.pos.ToVector3Shifted());
                Tools.SpawnFragment(__state.map, __state.pos.ToVector3Shifted());

                if (__instance.Corpse != null)
                {
                    __instance.Corpse.Destroy();
                }
            }
        }
        //不打已死之人+已死之人不打人+攻击上下文
        [HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.TryMeleeAttack))]
        public static class Patch_Pawn_MeleeVerbs_TryMeleeAttack
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn_MeleeVerbs __instance, Thing target)
            {
                CombatHitContext.Clear();
                Pawn attacker = __instance.Pawn;
                if (attacker != null && WargodDeathUtility.HasDyingHediff(attacker))
                {
                    if (attacker.jobs != null)
                    {
                        if (attacker.CurJobDef == JobDefOf.AttackMelee ||
                            attacker.CurJobDef == JobDefOf.AttackStatic)
                        {
                            attacker.jobs.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
                        }
                        attacker.jobs.ClearQueuedJobs();
                    }
                    return false;
                }

                Pawn targetPawn = target as Pawn;
                if (targetPawn == null || !WargodDeathUtility.HasDyingHediff(targetPawn))
                {
                    CombatHitContext.Set(__instance.Pawn, targetPawn);
                    return true;
                }
                return false;
            }

            [HarmonyPostfix]
            public static void Postfix()
            {
                CombatHitContext.Clear();
            }
        }
        //已死之人不打人*2
        [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.StartJob))]
        internal static class DyingNoAttackJobPatch
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn_JobTracker __instance, Job newJob)
            {
                if (newJob == null) return true;

                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (pawn == null || pawn.IsPlayerControlled) return true;
                if (!WargodDeathUtility.HasDyingHediff(pawn)) return true;

                if (newJob.def == JobDefOf.AttackMelee ||
                    newJob.def == JobDefOf.AttackStatic ||
                    newJob.def == JobDefOf.UseVerbOnThing)
                {
                    return false;
                }
                return true;
            }
        }
        //强者不死于斩杀线
        [HarmonyPatch(typeof(Pawn_HealthTracker))]
        [HarmonyPatch(nameof(Pawn_HealthTracker.ShouldBeDeadFromLethalDamageThreshold))]
        internal class HealthPatch
        {
            [HarmonyPostfix]
            public static void LDTCorrection(Pawn_HealthTracker __instance, ref bool __result)
            {
                bool flag = false;
                for (int i = 0; i < __instance.hediffSet.hediffs.Count; i++)
                {
                    if (__instance.hediffSet.hediffs[i] is Hediff_RWrd_PowerRoot)
                    {
                        flag = true;
                    }
                }
                if (flag)
                {
                    __result = false;
                }
            }
        }
        //强者不死于厚岩顶
        [HarmonyPatch(typeof(RoofCollapserImmediate))]
        [HarmonyPatch("DropRoofInCellPhaseOne")]
        class ThickRockRoofPatch
        {
            [HarmonyPrefix]
            public static bool NoThickRockRoofDead_Prefix(IntVec3 c, Map map, List<Thing> outCrushedThings)
            {
                try
                {
                    List<Thing> thingList = c.GetThingList(map);

                    thingList.RemoveAll(thing =>
                    {
                        if (thing is Pawn pawn)
                        {
                            return pawn.IsHavePowerRoot();
                        }
                        return false;
                    });

                    return true;
                }
                catch (Exception ex)
                {
                    Log.Error($"Exception in Patch5: {ex}");
                    return true;
                }
            }
        }
        //强者不死于杂鱼
        [HarmonyPatch(typeof(Thing))]
        [HarmonyPatch("TakeDamage")]
        public class Patch_Thing_TakeDamage
        {
            [HarmonyPrefix]
            public static bool Prefix(ref DamageInfo dinfo, Thing __instance)
            {
                if (__instance is Pawn pawn)
                {
                    if (dinfo.Instigator == pawn) return true;
                    if (pawn.IsHavePowerRoot())
                    {
                        Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
                        float num = root.energy.DamageImmunityThreshold;
                        /*Log.Message(pawn.Name.ToStringShort + "'s Damage Immunity Threshold: " + num.ToString() + " Current damage: " + dinfo.Amount.ToString());*/
                        if (dinfo.Amount <= num)
                        {
                            dinfo.SetAmount(0f);
                        }
                        else if (dinfo.Amount <= num * 1.5f)
                        {
                            dinfo.SetAmount(num);
                        }
                        else if ( dinfo.Amount <= num * 2)
                        {
                            dinfo.SetAmount(num * 1.25f);
                        }
                        root.beatenCounter++;
                    }
                }
                return true;
            }
        }
        //强者自动开盾
        [HarmonyPatch(typeof(ThingWithComps), nameof(ThingWithComps.PreApplyDamage))]
        static class Patch_PreApplyDamage_AutoShield
        {
            [HarmonyPrefix]
            static void Prefix(ThingWithComps __instance, ref DamageInfo dinfo)
            {
                if (!(__instance is Pawn pawn) || !pawn.IsHavePowerRoot()) return;
                if (pawn.Faction != null)
                {
                    if (pawn.Faction.IsPlayer) return;
                }
                var root = pawn.GetPowerRoot();
                if (pawn.NeedsRWrdSelfHeal())
                {
                    float reserve = pawn.GetRWrdSelfHealEnergyCost() + 200;
                    if (reserve > 0f && root.energy.energy <= reserve) return;
                }
                RWrd_PsyCastToggle ab = pawn.abilities?.GetAbility(RWrd_DefOf.RWrd_Ability_ProtectiveForce) as RWrd_PsyCastToggle;
                if (dinfo.Instigator == pawn) return;
                if (!DamageSourceContext.IsRangedDamage(dinfo)) return;
                Log.Message($"{pawn.Name} was shot by {dinfo.Def.label}. Current damage: {dinfo.Amount}. Damage Immunity Threshold: {root.energy.DamageImmunityThreshold}");
                if (dinfo.Amount < root.energy.DamageImmunityThreshold) return;
                if (ab == null || ab.isActive) return;
                ab.CompOfType<CompAbilityToggle_ProtectiveForce>()?.Apply();
            }
        }
        //护盾上下文获取
        [HarmonyPatch]
        public static class Patch_AllProjectileImpact_DamageContext
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                Assembly[] assembliesToScan =
                {
                    typeof(Projectile).Assembly,
                    typeof(TeslaProjectile).Assembly
                };

                foreach (Assembly assembly in assembliesToScan)
                {
                    foreach (Type type in assembly.GetTypes())
                    {
                        if (type == null || !typeof(Projectile).IsAssignableFrom(type)) continue;

                        MethodInfo method = type.GetMethod(
                            "Impact",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                            null,
                            new Type[] { typeof(Thing), typeof(bool) },
                            null);

                        if (method != null && !method.IsAbstract)
                        {
                            yield return method;
                        }
                    }
                }
            }

            [HarmonyPrefix]
            public static void Prefix()
            {
                DamageSourceContext.EnterProjectile();
            }

            [HarmonyFinalizer]
            public static void Finalizer()
            {
                DamageSourceContext.ExitProjectile();
            }
        }
        [HarmonyPatch(typeof(GenExplosion), nameof(GenExplosion.DoExplosion))]
        public static class Patch_GenExplosion_DoExplosion_DamageContext
        {
            [HarmonyPrefix]
            public static void Prefix()
            {
                DamageSourceContext.EnterExplosion();
            }

            [HarmonyFinalizer]
            public static void Finalizer()
            {
                DamageSourceContext.ExitExplosion();
            }
        }
        //强者免疫疾病事件
        [HarmonyPatch(typeof(IncidentWorker_Disease))]
        [HarmonyPatch("PotentialVictims")]
        public class Patch_IncidentWorker_Disease_PotentialVictims
        {
            [HarmonyPostfix]
            public static void Postfix(ref IEnumerable<Pawn> __result, IncidentWorker_Disease __instance)
            {
                __result = __result.Where(pawn => !pawn.IsHavePowerRoot());
            }
        }
        //强者免疫地块污染
        [HarmonyPatch(typeof(PollutionUtility))]
        [HarmonyPatch(nameof(PollutionUtility.PawnPollutionTickInterval))]
        public static class Patch_PollutionUtility_PawnPollutionTick
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn pawn, int delta)
            {
                if (pawn.IsHavePowerRoot())
                {
                    return false;
                }
                return true;
            }
        }
        //强者免疫毒气
        [HarmonyPatch(typeof(GasUtility))]
        [HarmonyPatch(nameof(GasUtility.PawnGasEffectsTickInterval))]
        public static class Patch_GasUtility_PawnGasEffectsTick
        {
            [HarmonyPrefix]
            public static bool Prefix(Pawn pawn)
            {
                if (pawn.IsHavePowerRoot())
                {
                    return false;
                }
                return true;
            }
        }
        //强者免疫吞噬兽
        [HarmonyPatch(typeof(CompDevourer))]
        [HarmonyPatch(nameof(CompDevourer.StartDigesting))]
        public static class CompDevourer_StartDigesting_Patch
        {
            [HarmonyPrefix]
            private static bool Prefix(LocalTargetInfo target)
            {
                return !target.Pawn.IsDevourImmune();
            }
        }
        //终极强者不死于灵能
        [HarmonyPatch(typeof(MentalStateHandler), nameof(MentalStateHandler.TryStartMentalState))]
        internal static class MentalStateHandler_UltimateBarrierPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(MentalStateHandler __instance, MentalStateDef stateDef,
                bool causedByMood, Pawn otherPawn, bool causedByDamage, bool causedByPsycast)
            {
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (pawn == null || !pawn.IsUltimate() || stateDef == null)
                {
                    return true;
                }
                if (!(stateDef.IsAggro || stateDef.beginLetterDef == LetterDefOf.NegativeEvent))
                {
                    return true;
                }
                if (causedByMood || causedByDamage)
                {
                    return true;
                }
                return otherPawn == null && !causedByPsycast;
            }
        }
        [HarmonyPatch(typeof(CompTargetEffect_Berserk), nameof(CompTargetEffect_Berserk.DoEffectOn))]
        internal static class CompTargetEffect_Berserk_BarrierPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Thing target)
            {
                return !(target is Pawn pawn && pawn.IsUltimate());
            }
        }
        [HarmonyPatch(typeof(CompTargetEffect_Manhunter), nameof(CompTargetEffect_Manhunter.DoEffectOn))]
        internal static class CompTargetEffect_Manhunter_BarrierPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Thing target)
            {
                return !(target is Pawn pawn && pawn.IsUltimate());
            }
        }
        //终极强者不会倒地
        [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.ShouldBeDowned))]
        internal static class Patch_ShouldBeDowned
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn_HealthTracker __instance, ref bool __result)
            {
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (__result && pawn != null && pawn.IsUltimate())
                {
                    __result = false;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned")]
        internal static class Patch_MakeDowned
        {
            [HarmonyPrefix]
            private static bool Prefix(Pawn_HealthTracker __instance)
            {
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                return pawn == null || !pawn.IsUltimate();
            }
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.Downed), MethodType.Getter)]
        internal static class Patch_Pawn_Downed
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn __instance, ref bool __result)
            {
                if (__result && __instance != null && __instance.IsUltimate())
                {
                    __result = false;
                }
            }
        }

        [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.Downed), MethodType.Getter)]
        internal static class Patch_HealthTracker_Downed
        {
            [HarmonyPostfix]
            private static void Postfix(Pawn_HealthTracker __instance, ref bool __result)
            {
                Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
                if (__result && pawn != null && pawn.IsUltimate())
                {
                    __result = false;
                }
            }
        }
        //终极强者不卡于伤口堆叠
        [HarmonyPatch(typeof(HediffMaker), nameof(HediffMaker.MakeHediff))]
        public static class MergedInjuryCreatePatch
        {
            public static bool Prefix(Pawn pawn, HediffDef def, BodyPartRecord partRecord, ref Hediff __result)
            {
                if (pawn == null || def == null || def.hediffClass != typeof(Hediff_Injury)) return true;
                Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
                if (root == null || root.energy == null || !root.energy.IsUltimate) return true;

                Hediff_MergedInjury injury = new Hediff_MergedInjury();
                injury.def = def;
                injury.pawn = pawn;
                injury.Part = partRecord;
                injury.loadID = Find.UniqueIDsManager.GetNextHediffID();
                injury.PostMake();
                __result = injury;
                return false;
            }
        }

        [HarmonyPatch(typeof(DamageWorker_AddInjury), "FinalizeAndAddInjury",
            new[] { typeof(Pawn), typeof(Hediff_Injury), typeof(DamageInfo), typeof(DamageResult) })]
        public static class MergedInjuryPatch
        {
            public static bool Prefix(Pawn pawn, Hediff_Injury injury, DamageInfo dinfo, DamageResult result)
            {
                Hediff_MergedInjury incoming = injury as Hediff_MergedInjury;
                if (incoming == null || dinfo.InstantPermanentInjury) return true;
                if (incoming.TryGetComp<HediffComp_GetsPermanent>()?.IsPermanent == true) return true;

                Hediff_MergedInjury existing = pawn.health.hediffSet.hediffs
                    .OfType<Hediff_MergedInjury>()
                    .FirstOrDefault(h => h != incoming
                        && h.Part == incoming.Part
                        && h.def == incoming.def
                        && h.sourceDef == incoming.sourceDef
                        && h.sourceLabel == incoming.sourceLabel
                        && h.sourceBodyPartGroup == incoming.sourceBodyPartGroup
                        && h.sourceHediffDef == incoming.sourceHediffDef
                        && h.sourceToolLabel == incoming.sourceToolLabel
                        && !h.IsTended()
                        && h.TryGetComp<HediffComp_GetsPermanent>()?.IsPermanent != true);
                if (existing == null) return true;

                float add = incoming.Severity;
                if (add <= 0f) return true;
                float partHealth = pawn.health.hediffSet.GetPartHealth(incoming.Part);
                existing.Severity += add;
                existing.mergedCount += incoming.mergedCount;
                result.totalDamageDealt += Mathf.Min(add, partHealth);
                result.wounded = true;
                result.AddPart(pawn, incoming.Part);
                result.AddHediff(existing);
                return false;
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
