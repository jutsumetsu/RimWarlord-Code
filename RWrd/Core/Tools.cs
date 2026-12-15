using Electromagnetic.Abilities;
using Electromagnetic.ModExtension;
using Electromagnetic.Setting;
using Electromagnetic.UI;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Electromagnetic.Core
{
    /// <summary>
    /// 工具箱
    /// </summary>
    [StaticConstructorOnStartup]
    public static class Tools
    {
        /// <summary>
        /// 检测中文语言
        /// </summary>
        public static bool IsChineseLanguage
        {
            get
            {
                return LanguageDatabase.activeLanguage.ToString() == "Simplified Chinese" || LanguageDatabase.activeLanguage.ToString() == "Traditional Chinese";
            }
        }
        /// <summary>
        /// 在攻击吗
        /// </summary>
        /// <param name="pawn"></param>
        /// <returns></returns>
        public static bool IsAttacking(this Pawn pawn)
        {
            if (pawn?.CurJob is Job job)
            {
                var def = job.def;
                if (def == JobDefOf.AttackMelee || def == JobDefOf.AttackStatic)
                {
                    if (job.targetA.HasThing)
                    {
                        Thing t = job.targetA.Thing;
                        if (t != null && !t.Destroyed)
                            return true;
                    }
                }
            }
            if (pawn.stances.curStance is Stance_Busy busy)
                return busy.focusTarg.IsValid && (busy.verb is Verb_MeleeAttack || busy.verb is Verb_CastAbility);
            return false;
        }
        /// <summary>
        /// 打断原地近战状态
        /// </summary>
        /// <param name="pawn"></param>
        /// <returns></returns>
        public static bool WantToBreakMeleeAttackForAbility(Pawn pawn)
        {
            if (pawn == null) return false;
            if (pawn.CurJob == null)
            {
                /*Log.Message("Where the job???");*/
                return false;
            }
            Job job = pawn.CurJob;
            if (job.def == null)
            {
                /*Log.Message("Where the JobDef???");*/
                return false;
            }
            /*Log.Message($"{pawn.LabelShort} job={job?.def?.defName ?? "null"} ");*/
            if (job.def != JobDefOf.AttackStatic && job.def != JobDefOf.AttackMelee)
            {
                /*Log.Message("Isn't MeleeAttack");*/
                return false;
            }
            if (job.targetA == null)
            {
                /*Log.Message("Where the target???");*/
                return false;
            }
            /*Log.Message($"target={job?.targetA.Thing?.LabelShort ?? "none"} ");*/
            if (!job.targetA.HasThing) return false;
            if (!(job.targetA.Thing is Pawn)) return false;
            Pawn target = job.targetA.Thing as Pawn;
            if (target.Destroyed || target.Dead || !target.HostileTo(pawn)) return false;
            if (pawn.abilities == null) return false;
            /*Log.Message($"stance={pawn.stances.curStance?.GetType().Name ?? "null"} " +
                $"attackVerbs={pawn.abilities?.AllAbilitiesForReading.Count(a => a.def.aiCanUse) ?? 0}");*/
            return pawn.abilities.AICastableAbilities(target, offensive: true).Count > 0;
        }
        /// <summary>
        /// 角度工具
        /// </summary>
        /// <param name="p1">目标点</param>
        /// <param name="p2">原点</param>
        /// <returns></returns>
        public static double PointsAngleTool(IntVec3 p1, IntVec3 p2)
        {
            return Math.Atan2((double)(p2.x - p1.x), (double)(p2.z - p1.z)) * 180.0 / 3.141592653589793;
        }
        /// <summary>
        /// 最终伤害计算
        /// </summary>
        /// <param name="root">力量之源</param>
        /// <param name="baseDamage">基础伤害</param>
        /// <param name="masteryOffset">精通加成</param>
        /// <returns></returns>
        public static float FinalDamage(Hediff_RWrd_PowerRoot root, float baseDamage, float masteryOffset = 0, bool applyAbilityCorrection = false)
        {
            float damageAmount = 0;
            damageAmount += baseDamage + root.energy.AvailableLevel + root.energy.FinalLevelOffset + masteryOffset;
            /*Log.Warning($"基础伤害: {baseDamage}");*/
            if (root.energy.IsUltimate)
            {
                damageAmount += (int)Math.Floor(root.energy.PowerEnergy);
            }
            damageAmount *= root.energy.Multiplier;
            if (applyAbilityCorrection)
            {
                float MCF = root.pawn.GetStatValue(StatDefOf.MeleeCooldownFactor);
                int APS = (int)Math.Ceiling(1 / (2 * MCF));
                if (APS > 1) damageAmount *= APS;
            }
            /*Log.Warning($"伤害计算结果: {damageAmount}");*/
            return damageAmount;
        }
        /// <summary>
        /// 对单个部位造成绕过护甲/减伤的固定伤害；返回实际扣除量。
        /// </summary>
        public static float ApplyTrueDamage(Pawn pawn, BodyPartRecord part, float amount, DamageDef damageDef, Thing instigator = null)
        {
            if (pawn == null || pawn.Dead || part == null || damageDef == null || amount <= 0f) return 0f;
            if (WargodDeathUtility.HasDyingHediff(pawn)) return 0f;
            if (instigator is Pawn attacker && WargodDeathUtility.HasDyingHediff(attacker)) return 0f;

            float partHealth = pawn.health.hediffSet.GetPartHealth(part);
            if (partHealth <= 0f) return 0f;

            float applied = Mathf.Min(amount, partHealth);
            HediffDef injuryDef = HealthUtility.GetHediffDefFromDamage(damageDef, pawn, part);
            if (injuryDef == null) injuryDef = damageDef.hediff;
            if (injuryDef == null) return 0f;

            Hediff_Injury injury = HediffMaker.MakeHediff(injuryDef, pawn, part) as Hediff_Injury;
            if (injury == null) return 0f;
            injury.Severity = applied;

            DamageInfo dinfo = new DamageInfo(
                def: damageDef,
                amount: applied,
                armorPenetration: 0f,
                instigator: instigator,
                hitPart: part,
                instigatorGuilty: false);
            pawn.health.AddHediff(injury, null, dinfo, null);

            return applied;
        }
        public static bool IsPartDestroyed(Pawn pawn, BodyPartRecord part)
        {
            if (pawn == null || part == null) return true;
            return pawn.health.hediffSet.PartIsMissing(part)
                || pawn.health.hediffSet.GetPartHealth(part) <= 0f;
        }

        private static BodyPartRecord FindBodyPart(Pawn pawn, string defName)
        {
            if (pawn == null || pawn.RaceProps == null || pawn.RaceProps.body == null) return null;
            return pawn.RaceProps.body.AllParts.FirstOrDefault(p => p.def.defName == defName);
        }

        private static BodyPartRecord FindBrain(Pawn pawn)
        {
            if (pawn == null || pawn.RaceProps == null || pawn.RaceProps.body == null) return null;
            return pawn.RaceProps.body.AllParts.FirstOrDefault(p =>
                p.def.tags != null && p.def.tags.Contains(BodyPartTagDefOf.ConsciousnessSource));
        }

        private static BodyPartRecord FindHeart(Pawn pawn)
        {
            return FindBodyPart(pawn, "Heart");
        }

        private static float HandCoverage(Pawn pawn)
        {
            BodyPartRecord hand = pawn?.RaceProps?.body?.AllParts
                .FirstOrDefault(p => p.def == BodyPartDefOf.Hand);
            return hand != null ? hand.coverageAbs : 0.14f;
        }

        private const float RibcageOpenFraction = 0.25f;

        public static bool IsShellOpen(Pawn pawn, BodyPartRecord shell)
        {
            if (pawn == null || shell == null) return true;
            if (IsPartDestroyed(pawn, shell)) return true;

            float max = shell.def.GetMaxHealth(pawn);
            if (max <= 0f) return true;
            float lost = 1f - pawn.health.hediffSet.GetPartHealth(shell) / max;

            float threshold;
            if (shell.def.defName == "Ribcage")
            {
                threshold = RibcageOpenFraction;
            }
            else
            {
                float shellCoverage = shell.coverageAbs;
                if (shellCoverage <= 0f) return true;
                threshold = Mathf.Clamp01(HandCoverage(pawn) / shellCoverage);
            }
            return lost >= threshold;
        }

        private static bool TryGetRegion(Pawn pawn, string shellDefName,
            out BodyPartRecord shell, out BodyPartRecord vital)
        {
            shell = FindBodyPart(pawn, shellDefName);
            vital = shellDefName == "Skull" ? FindBrain(pawn) : FindHeart(pawn);
            if (shell == null || vital == null) return false;
            if (IsPartDestroyed(pawn, vital)) return false;
            return true;
        }
        public static bool CanUseHitPartSystem(Pawn attacker, Pawn victim)
        {
            if (attacker == null || victim == null || victim.Dead || attacker == victim) return false;
            if (!attacker.IsHavePowerRoot()) return false;
            Hediff_RWrd_PowerRoot root = attacker.GetPowerRoot();
            if (root?.energy == null) return false;
            if (attacker.MentalStateDef == MentalStateDefOf.SocialFighting && root.noFightDeath)
                return false;
            return victim.IsHavePowerRoot() || CombatThreat.HighChallengeHuman(attacker, victim);
        }
        /// <summary>
        /// 精准命中率：MeleeHitChance + 双方 level/complete realm 差值修正。
        /// </summary>
        public static bool ShouldPreciseHit(Pawn attacker, Pawn victim)
        {
            if (!CanUseHitPartSystem(attacker, victim)) return false;
            Hediff_RWrd_PowerRoot aRoot = attacker.GetPowerRoot();
            if (aRoot?.energy == null) return false;
            int levelDifference = 0;
            int crDifference = 0;
            if (victim.IsHavePowerRoot())
            {
                Hediff_RWrd_PowerRoot vRoot = victim.GetPowerRoot();
                if (vRoot?.energy == null) return false;
                levelDifference = aRoot.energy.AvailableLevel + aRoot.energy.FinalLevelOffset
                    - vRoot.energy.AvailableLevel - vRoot.energy.FinalLevelOffset;
                crDifference = aRoot.energy.AvailableCompleteRealm() - vRoot.energy.AvailableCompleteRealm();
            }
            float levelGap = Mathf.Clamp(levelDifference, -20f, 20f);
            float realmGap = Mathf.Clamp(crDifference, -40f, 40f);

            StatDef stat = StatDefOf.MeleeHitChance;
            float baseScore = attacker.GetStatValue(stat, false);
            float adjustedBase = baseScore + levelGap + realmGap;
            float chance = stat.postProcessCurve != null
                ? Mathf.Clamp01(stat.postProcessCurve.Evaluate(adjustedBase))
                : Mathf.Clamp01(adjustedBase / 100f);
            return Rand.Chance(chance);
        }

        /// <summary>
        /// 磁场强者对磁场强者时返回当前应命中的外层或已开壳内层；返回 null 表示保持原版随机。
        /// forcePrecise=true 用于一百万匹，跳过命中率掷骰。
        /// </summary>
        public static BodyPartRecord SelectHitPart(Pawn attacker, Pawn victim, bool forcePrecise = false)
        {
            if (forcePrecise)
            {
                if (!CanUseHitPartSystem(attacker, victim)) return null;
            }
            else if (!ShouldPreciseHit(attacker, victim)) return null;

            bool hasFace = TryGetRegion(victim, "Skull", out BodyPartRecord skull, out BodyPartRecord brain);
            bool hasChest = TryGetRegion(victim, "Ribcage", out BodyPartRecord ribcage, out BodyPartRecord heart);
            if (!hasFace && !hasChest) return null;

            if (hasFace && hasChest)
            {
                bool faceOpen = IsShellOpen(victim, skull);
                bool chestOpen = IsShellOpen(victim, ribcage);
                if (faceOpen && chestOpen) return Rand.Chance(0.5f) ? brain : heart;
                if (faceOpen) return brain;
                if (chestOpen) return heart;
                return Rand.Chance(0.5f) ? skull : ribcage;
            }
            if (hasFace) return IsShellOpen(victim, skull) ? brain : skull;
            return IsShellOpen(victim, ribcage) ? heart : ribcage;
        }

        /// <summary>
        /// 外壳对应的内层和冲击传导比例：Skull→Brain 0.1%~1%，Ribcage→Heart 5%~15%。
        /// </summary>
        public static BodyPartRecord GetImpactVital(Pawn victim, BodyPartRecord shell, out float ratio)
        {
            ratio = 0f;
            if (victim == null || shell == null) return null;

            if (shell.def.defName == "Skull")
            {
                ratio = Rand.Range(0.001f, 0.01f);
                return FindBrain(victim);
            }
            if (shell.def.defName == "Ribcage")
            {
                ratio = Rand.Range(0.05f, 0.15f);
                return FindHeart(victim);
            }
            return null;
        }
        /// <summary>
        /// 近战一次命中的预期伤害；不含 0.8~1.2 随机浮动
        /// </summary>
        public static float ExpectedMeleeDamage(Pawn pawn)
        {
            if (pawn == null)
            {
                return 0f;
            }
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null)
            {
                return 0f;
            }
            Verb_MeleeAttackDamage verb = pawn.verbTracker.AllVerbs
                .OfType<Verb_MeleeAttackDamage>().FirstOrDefault();
            if (verb == null)
            {
                return 0f;
            }
            float baseDamage = verb.verbProps.AdjustedMeleeDamageAmount(verb, pawn);
            float damage = Tools.FinalDamage(root, baseDamage);
            return damage * root.energy.outputPower;
        }
        public static int ExpectedWaveDamage(Pawn pawn)
        {
            if (pawn == null) return 0;
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null) return 0;
            return Mathf.FloorToInt((root.energy.DamageImmunityThreshold - 5f) * root.energy.wavePower);
        }
        public static float ExpectedWaveRange(Pawn pawn)
        {
            if (pawn == null) return 0;
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null) return 0;
            float radius = 0.7f + (float)Math.Ceiling(root.energy.AvailableLevel / 20f) * 0.5f;
            radius *= RWrdSettings.WaveRangeFactor * root.energy.waveRange;
            radius = Math.Min(radius, 56);
            return radius;
        }
        /// <summary>
        /// 技能一次命中的预期伤害；直接伤害部分
        /// </summary>
        public static float ExpectedAbilityDamage(Pawn pawn, RWrd_AbilityBase ability)
        {
            if (pawn == null || ability == null)
            {
                return 0f;
            }
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null)
            {
                return 0f;
            }
            float baseDamage = 0f;
            int masteryOffset = 0;
            List<AbilityComp> comps = ability.comps;
            if (comps != null)
            {
                for (int i = 0; i < comps.Count; i++)
                {
                    CompAbilityEffect_Electromagnetic comp = comps[i] as CompAbilityEffect_Electromagnetic;
                    if (comp != null)
                    {
                        if (comp.baseDamage > 0f) baseDamage += comp.baseDamage;
                        if (comp.masteryOffset > 0f) masteryOffset += comp.masteryOffset;
                    }
                }
            }
            if (baseDamage <= 0f)
            {
                return 0f;
            }
            float damage = Tools.FinalDamage(root, baseDamage, masteryOffset, true);
            return damage * ability.outputPower;
        }
        public static Hediff_TargetBase MakeEMHediff(HediffDef def, Pawn pawn, Hediff_RWrd_PowerRoot root, BodyPartRecord partRecord = null)
        {
            if (pawn == null)
            {
                Log.Error("Cannot make hediff " + def + " for null pawn.");
                return null;
            }
            Hediff_TargetBase hediff = (Hediff_TargetBase)Activator.CreateInstance(def.hediffClass);
            hediff.def = def;
            hediff.pawn = pawn;
            hediff.Part = partRecord;
            hediff.root = root;
            hediff.loadID = Find.UniqueIDsManager.GetNextHediffID();
            hediff.PostMake();
            return hediff;
        }
        public static Hediff_RWrd_PowerRoot MakePowerRoot(HediffDef def, Pawn pawn, bool Qigong = false, bool newBorn = false, bool starter = false)
        {
            if (pawn == null)
            {
                Log.Error("Cannot make hediff " + ((def != null) ? def.ToString() : null) + " for null pawn.");
                return null;
            }
            Hediff_RWrd_PowerRoot hediff = (Hediff_RWrd_PowerRoot)Activator.CreateInstance(def.hediffClass);
            hediff.def = def;
            hediff.pawn = pawn;
            hediff.Part = null;
            hediff.Qigong = Qigong;
            hediff.newBorn = newBorn;
            hediff.loadID = Find.UniqueIDsManager.GetNextHediffID();
            hediff.PostMake();
            return hediff;
        }
        public static IEnumerable<TResult> SelectNotNull<TSource, TResult>(
            this IEnumerable<TSource> source,
            Func<TSource, IEnumerable<TResult>> selector)
        {
            return source
                .Select(selector)
                .Where(enumerable => enumerable != null)
                .SelectMany(enumerable => enumerable);
        }
        /// <summary>
        /// 移除已存在的健康状态
        /// </summary>
        /// <param name="pawn"></param>
        /// <param name="defToRemove"></param>
        public static void RemoveHediffIfExists(Pawn pawn, HediffDef defToRemove)
        {
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(defToRemove);
            if (hediff != null)
            {
                pawn.health.RemoveHediff(hediff);
            }
        }
        /// <summary>
        /// 一百万匹力量
        /// </summary>
        /// <param name="caster"></param>
        /// <param name="victim"></param>
        public static void MillionHp(Pawn caster, Pawn victim, DamageInfo? dinfo = null)
        {
            Hediff_RWrd_PowerRoot Croot = caster.GetPowerRoot();
            bool VPowerful = victim.IsHavePowerRoot();
            bool CUltimate = Croot.energy.IsUltimate;

            if (VPowerful)
            {
                Hediff_RWrd_PowerRoot Vroot = victim.GetPowerRoot();
                bool VUltimate = Vroot != null && Vroot.energy != null && Vroot.energy.IsUltimate;

                if (dinfo != null)
                {
                    MHPTakeDamage((DamageInfo)dinfo, caster, victim);
                }
                if (!victim.Dead && (!VUltimate || CUltimate))
                {
                    WargodDeathUtility.ForceDying(victim);
                }
            }
            else
            {
                if (dinfo != null)
                {
                    MHPTakeDamage((DamageInfo)dinfo, caster, victim);
                }
                if (!victim.Dead)
                {
                    victim.Kill(dinfo);
                }
            }

            if (CUltimate)
            {
                int reduceEnergy = Croot.energy.MaxEnergy >= 5000 ? Mathf.CeilToInt(Croot.energy.MaxEnergy * 0.25f) : 1000;
                Croot.energy.SetEnergy(-reduceEnergy);
                Croot.SDTolerance += 1;
                Croot.SDRecharge = true;
                Croot.SDRechargeTime = 60;
            }
            else
            {
                int rrMin = 1 + Mathf.FloorToInt(Croot.SDTolerance / 60);
                int rrMax = 6 - Mathf.CeilToInt(Croot.SDTolerance / 25);
                int fateDice = UnityEngine.Random.Range(1, 101);
                int bonus = RimpsycheBridge.GetMillionHpBonus(caster);
                int tolerence = Mathf.Clamp(RWrdSettings.SDDefaultSuccessRate + Croot.SDTolerance + bonus, 0, 100);
                if (Croot.SDTolerance < 90)
                {
                    if (fateDice <= tolerence)
                    {
                        Tools.ExplodeBack(caster);
                        Croot.SDTolerance += 1;
                    }
                    else
                    {
                        Tools.ExplodeBack(caster);
                        WargodDeathUtility.ForceDying(caster);
                    }
                }
                else
                {
                    Croot.energy.SetPowerFlow(100000);
                }
                Croot.energy.level -= UnityEngine.Random.Range(rrMin, rrMax);
                Croot.energy.Oexp = Croot.energy.Exp;
                Croot.SDWeak = true;
            }
            Croot.SelfDestruction = false;
        }
        private static void MHPTakeDamage(DamageInfo dinfo, Pawn caster, Pawn victim)
        {
            DamageInfo value = (DamageInfo)dinfo;
            BodyPartRecord part = Tools.SelectHitPart(caster, victim, true);
            if (part != null)
            {
                float applied = Tools.ApplyTrueDamage(victim, part, value.Amount, value.Def, caster);
                BodyPartRecord vital = Tools.GetImpactVital(victim, part, out float ratio);
                if (vital != null && !Tools.IsPartDestroyed(victim, vital))
                {
                    Tools.ApplyTrueDamage(victim, vital, applied * ratio, value.Def, caster);
                }
            }
            else
            {
                victim.TakeDamage(value);
            }
        }
        /// <summary>
        /// 爆背
        /// </summary>
        /// <param name="pawn"></param>
        public static void ExplodeBack(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.health == null || pawn.health.hediffSet == null) return;

            BodyPartRecord[] backParts = pawn.RaceProps.body.AllParts
                .Where(part => part.def.defName == "Spine"
                    || part.def.defName == "Ribcage"
                    || part.def.defName == "Pelvis")
                .ToArray();

            for (int i = 0; i < backParts.Length; i++)
            {
                BodyPartRecord part = backParts[i];
                if (pawn.health.hediffSet.PartIsMissing(part)) continue;

                float health = pawn.health.hediffSet.GetPartHealth(part);
                if (health > 0f)
                {
                    Tools.ApplyTrueDamage(pawn, part, health * 0.5f, DamageDefOf.Bomb, pawn);
                }
            }
        }
        /// <summary>
        /// 生成区间[min, max]内符合正态分布的随机数
        /// </summary>
        /// <param name="min"></param>
        /// <param name="max"></param>
        /// <returns></returns>
        public static float GaussianRandom(float min, float max)
        {
            if (min > max)
            {
                (max, min) = (min, max);
            }

            float mean = (min + max) / 2f;
            float stdDev = (max - min) / 6f;

            // 区间退化时直接返回边界值，避免除零/死循环
            if (stdDev <= 0f)
                return mean;

            while (true)
            {
                // UnityEngine.Random.Range(0f, 1f) 返回 [0, 1)
                float u1 = 1.0f - UnityEngine.Random.Range(0f, 1f); // u1 ∈ (0, 1]
                float u2 = 1.0f - UnityEngine.Random.Range(0f, 1f); // u2 ∈ (0, 1]

                float randStdNormal = Mathf.Sqrt(-2f * Mathf.Log(u1))
                                    * Mathf.Sin(2f * Mathf.PI * u2);

                float randNormal = mean + stdDev * randStdNormal;

                // 3σ 内直接接受；约 0.27% 概率落入尾部，触发重采样
                if (randNormal >= min && randNormal <= max)
                    return randNormal;
            }
        }
        /// <summary>
        /// 带强度参数的重载
        /// </summary>
        /// <param name="min"></param>
        /// <param name="max"></param>
        /// <param name="strength"></param>
        /// <returns></returns>
        public static float GaussianRandom(float min, float max, float strength, bool resample = false)
        {
            if (min > max)
            {
                float t = min;
                min = max;
                max = t;
            }

            strength = Mathf.Clamp(strength, 0.1f, 10f);

            float mean = (min + max) / 2f;
            float width = max - min;
            float stdDev = width / (2f * strength);

            // 区间退化，直接返回中心值，避免死循环
            if (stdDev <= 0f)
                return mean;

            while (true)
            {
                // UnityEngine.Random.Range(0f, 1f) 返回 [0, 1)
                // 1 - 后得到 (0, 1]，避免 Log(0)
                float u1 = 1.0f - UnityEngine.Random.Range(0f, 1f);
                float u2 = 1.0f - UnityEngine.Random.Range(0f, 1f);

                float randNormal = mean
                    + stdDev
                    * Mathf.Sqrt(-2f * Mathf.Log(u1))
                    * Mathf.Sin(2f * Mathf.PI * u2);

                if (!resample)
                    return Mathf.Clamp(randNormal, min, max);

                // 超出 [min, max] 则重采样
                if (randNormal >= min && randNormal <= max)
                    return randNormal;
            }
        }
        [Obsolete("一百万匹自伤已改用 ExplodeBack 真伤，不再使用随机伤势。")]
        public static void DamageUntilSI(Pawn p, bool allowBleedingWounds = true, ThingDef sourceDef = null, BodyPartGroupDef bodyGroupDef = null)
        {
            if (p.Downed)
            {
                return;
            }
            HediffSet hediffSet = p.health.hediffSet;
            p.health.forceDowned = true;
            IEnumerable<BodyPartRecord> source = from x in Tools.HittablePartsViolence(hediffSet)
                                                 where !p.health.hediffSet.hediffs.Any((Hediff y) => y.Part == x && y.CurStage != null && y.CurStage.partEfficiencyOffset < 0f)
                                                 select x;
            int num = 0;
            bool seriousInjury = p.health.summaryHealth.SummaryHealthPercent <= 0.3;
            while (num < 100 && !seriousInjury && source.Any<BodyPartRecord>())
            {
                num++;
                BodyPartRecord bodyPartRecord = source.RandomElementByWeight((BodyPartRecord x) => x.coverageAbs);
                int num2 = Mathf.RoundToInt(UnityEngine.Random.Range(p.GetPowerRoot().energy.DamageImmunityThreshold, hediffSet.GetPartHealth(bodyPartRecord) / 10));
                float statValue = p.GetStatValue(StatDefOf.IncomingDamageFactor, true, -1);
                if (statValue > 0f)
                {
                    num2 = (int)((float)num2 / statValue);
                }
                num2 -= 3;
                if (num2 > 0 && (num2 >= 8 || num >= 250))
                {
                    if (num > 275)
                    {
                        num2 = Rand.Range(1, 8);
                    }
                    DamageDef damageDef = DamageDefOf.Bomb;
                    int num3 = Rand.RangeInclusive(Mathf.RoundToInt((float)num2 * 0.65f), num2);
                    HediffDef hediffDefFromDamage = HealthUtility.GetHediffDefFromDamage(damageDef, p, bodyPartRecord);
                    if (!p.health.WouldDieAfterAddingHediff(hediffDefFromDamage, bodyPartRecord, (float)num3 * p.GetStatValue(StatDefOf.IncomingDamageFactor, true, -1)))
                    {
                        DamageInfo dinfo = new DamageInfo(damageDef, (float)num3, 999f, -1f, null, bodyPartRecord, null, DamageInfo.SourceCategory.ThingOrUnknown, null, true, true, QualityCategory.Normal, false);
                        dinfo.SetAllowDamagePropagation(false);
                        DamageWorker.DamageResult damageResult = p.TakeDamage(dinfo);
                        if (damageResult.hediffs != null)
                        {
                            foreach (Hediff hediff in damageResult.hediffs)
                            {
                                if (sourceDef != null)
                                {
                                    hediff.sourceDef = sourceDef;
                                }
                                if (bodyGroupDef != null)
                                {
                                    hediff.sourceBodyPartGroup = bodyGroupDef;
                                }
                            }
                        }
                    }
                }
            }
            if (p.Dead && !p.kindDef.forceDeathOnDowned)
            {
                StringBuilder stringBuilder = new StringBuilder();
                stringBuilder.AppendLine(p + " died during GiveInjuriesToForceDowned");
                for (int i = 0; i < p.health.hediffSet.hediffs.Count; i++)
                {
                    stringBuilder.AppendLine("   -" + p.health.hediffSet.hediffs[i]);
                }
                Log.Error(stringBuilder.ToString());
            }
            p.health.forceDowned = false;
        }
        /// <summary>
        /// 处理文化自定义拓展
        /// </summary>
        /// <param name="ideo"></param>
        public static void resolveRWrdIdeoCustom(this Ideo ideo, IdeoCustom ideoCustom)
        {
            if (ideo == null || ideoCustom == null) return;
            if (ideo.GetPrecept(RWrd_DefOf.IdeoRole_Leader) is Precept_RoleSingle leader)
            {
                leader.ApparelRequirements?.Clear();
            }
            if (ideo.GetPrecept(RWrd_DefOf.IdeoRole_Moralist) is Precept_RoleSingle moralist)
            {
                moralist.ApparelRequirements?.Clear();
            }
            List<PreceptDef> forced = ideoCustom.forcedPrecepts ?? new List<PreceptDef>();
            HashSet<IssueDef> exclusiveIssues = new HashSet<IssueDef>();
            for (int i = 0; i < forced.Count; i++)
            {
                PreceptDef def = forced[i];
                if (def == null || def.issue == null) continue;
                if (def.allowDuplicates || def.maxCount != 1) continue;
                if (typeof(Precept_Role).IsAssignableFrom(def.preceptClass)) continue;
                exclusiveIssues.Add(def.issue);
            }

            if (exclusiveIssues.Count > 0)
            {
                List<Precept> remove = ideo.PreceptsListForReading
                    .Where(p => p.def.issue != null
                        && exclusiveIssues.Contains(p.def.issue)
                        && !forced.Contains(p.def))
                    .ToList();
                for (int i = 0; i < remove.Count; i++)
                {
                    ideo.RemovePrecept(remove[i], replacing: true);
                }
            }

            for (int i = 0; i < forced.Count; i++)
            {
                PreceptDef def = forced[i];
                if (def == null) continue;
                if (ideo.PreceptsListForReading.Any(p => p.def == def)) continue;
                ideo.AddPrecept(PreceptMaker.MakePrecept(def), true);
            }

            List<ThingDef> softDesire = ideoCustom.apparelDesiredSoft ?? new List<ThingDef>();
            for (int i = 0; i < softDesire.Count; i++)
            {
                ThingDef apparel = softDesire[i];
                if (apparel == null) continue;

                List<Precept_Apparel> sameApparel = ideo.PreceptsListForReading
                    .OfType<Precept_Apparel>()
                    .Where(p => p.apparelDef == apparel)
                    .ToList();
                for (int j = 0; j < sameApparel.Count; j++)
                {
                    ideo.RemovePrecept(sameApparel[j], replacing: true);
                }

                Precept_Apparel desireSoft = PreceptMaker.MakePrecept(RWrd_DefOf.ApparelDesired_Soft_Subordinate) as Precept_Apparel;
                if (desireSoft == null) continue;
                desireSoft.apparelDef = apparel;
                ideo.AddPrecept(desireSoft, true);
            }
        }
        public static bool NotMyEnemy(Pawn pawn, Pawn other)
        {
            if (other.HostileTo(pawn)) return false;
            if (pawn.Faction == null) return true;
            if (other.Faction == null) return true;
            return other.Faction == pawn.Faction || pawn.Faction.RelationKindWith(other.Faction) > FactionRelationKind.Hostile;
        }
        /// <summary>
        /// 设置派系盟友关系
        /// </summary>
        /// <param name="a"></param>
        /// <param name="b"></param>
        public static void MakeAllyRelation(RimWorld.Faction a, RimWorld.Faction b)
        {
            FactionRelation factionRelation = new FactionRelation();
            factionRelation.other = b;
            factionRelation.baseGoodwill = 100;
            factionRelation.kind = FactionRelationKind.Ally;
            var aRelations = Traverse.Create(a).Field<List<FactionRelation>>("relations").Value;
            aRelations.Add(factionRelation);
            FactionRelation factionRelation2 = new FactionRelation();
            factionRelation2.other = a;
            factionRelation2.baseGoodwill = 100;
            factionRelation2.kind = FactionRelationKind.Ally;
            var bRelations = Traverse.Create(b).Field<List<FactionRelation>>("relations").Value;
            bRelations.Add(factionRelation2);
        }
        /// <summary>
        /// 设置小人性别
        /// </summary>
        /// <param name="pawn"></param>
        /// <param name="gender"></param>
        public static void SetPawnGender(this Pawn pawn, Gender gender)
        {
            if (pawn != null)
            {
                pawn.gender = gender;
                Messages.Message(gender.ToString(), MessageTypeDefOf.SilentInput);
                pawn.SetDirty();
            }
        }
        public static void SpawnFragment(Pawn pawn)
        {
            if (pawn == null || pawn.Map == null) return;
            SpawnFragment(pawn.Map, pawn.DrawPos);
        }

        public static void SpawnFragment(Map map, Vector3 pos)
        {
            if (map == null) return;

            FleckCreationData data = FleckMaker.GetDataStatic(
                pos + new Vector3(Rand.Range(-0.2f, 0.2f), 0f, Rand.Range(-0.2f, 0.2f)),
                map,
                FleckDefOf.MicroSparks,
                Rand.Range(0.8f, 1.2f));
            data.rotationRate = Rand.Range(-12f, 12f);
            data.velocityAngle = (float)Rand.Range(35, 45);
            data.velocitySpeed = Rand.Range(0.5f, 0.7f);
            map.flecks.CreateFleck(data);
        }
        private static IEnumerable<BodyPartRecord> HittablePartsViolence(HediffSet bodyModel)
        {
            return from x in bodyModel.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Undefined, null, null)
                   where x.depth == BodyPartDepth.Outside || (x.depth == BodyPartDepth.Inside && x.def.IsSolid(x, bodyModel.hediffs))
                   select x;
        }
        public static int IntRestrict(float preNum)
        {
            return (int)Math.Min(preNum, int.MaxValue);
        }
        internal static void SetMemberValue(this object obj, string name, object value)
        {
            BindingFlags bindingAttr = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo fieldInfo = (obj != null) ? obj.GetType().GetField(name, bindingAttr) : null;
            if (fieldInfo != null)
            {
                fieldInfo.SetValue(obj, value);
            }
        }
        public static void SetFMOIcon(this FloatMenuOption fmo, Texture2D t)
        {
            bool flag = t != null;
            if (flag)
            {
                fmo.SetMemberValue("iconTex", t);
            }
        }
        internal static Texture2D GetTIcon<T>(this T def, Selected s = null)
        {
            Texture2D texture2D = null;
            bool flag = typeof(T) == typeof(ThingDef);
            if (flag)
            {
                texture2D = (def as ThingDef).uiIcon;
            }
            else
            {
                bool flag2 = typeof(T) == typeof(Ability);
                if (flag2)
                {
                    texture2D = (def as Ability).def.uiIcon;
                }
                else
                {
                    bool flag3 = typeof(T) == typeof(AbilityDef);
                    if (flag3)
                    {
                        texture2D = (def as AbilityDef).uiIcon;
                    }
                    else
                    {
                        bool flag4 = typeof(T) == typeof(HairDef);
                        if (flag4)
                        {
                            texture2D = (def as HairDef).Icon;
                        }
                        else
                        {
                            bool flag5 = typeof(T) == typeof(BeardDef);
                            if (flag5)
                            {
                                texture2D = (def as BeardDef).Icon;
                            }
                            else
                            {
                                bool flag6 = typeof(T) == typeof(GeneDef);
                                if (flag6)
                                {
                                    texture2D = (def as GeneDef).Icon;
                                }
                                else
                                {
                                    bool flag7 = typeof(T) == typeof(XenotypeDef);
                                    if (flag7)
                                    {
                                        texture2D = (def as XenotypeDef).Icon;
                                    }
                                    else
                                    {
                                        bool flag8 = typeof(T) == typeof(TattooDef);
                                        if (flag8)
                                        {
                                            texture2D = (def as TattooDef).Icon;
                                    }
                                        else
                                        {
                                            bool flag10 = typeof(T) == typeof(ThingStyleDef);
                                            if (flag10)
                                            {
                                                texture2D = UIPrimitives.IconForStyleCustom(s, def as ThingStyleDef);
                                            }
                                            else
                                            {
                                                bool flag11 = typeof(T) == typeof(ThingCategoryDef);
                                                if (flag11)
                                                {
                                                    texture2D = (def as ThingCategoryDef).icon;
                                                }
                                                else
                                                {
                                                    bool flag12 = typeof(T) == typeof(CustomXenotype);
                                                    if (flag12)
                                                    {
                                                        XenotypeIconDef iconDef = (def as CustomXenotype).IconDef;
                                                        texture2D = ((iconDef != null) ? iconDef.Icon : null);
                                                    }
                                                    else
                                                    {
                                                        bool flag13 = typeof(T) == typeof(Gene);
                                                        if (flag13)
                                                        {
                                                            texture2D = (def as Gene).def.Icon;
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            return (texture2D == BaseContent.BadTex) ? null : texture2D;
        }
        internal static string SubstringBackwardFrom(this string text, string startFrom, bool withoutIt = true)
        {
            bool flag = text != null;
            if (flag)
            {
                int num = text.LastIndexOf(startFrom);
                bool flag2 = num >= 0;
                if (flag2)
                {
                    if (withoutIt)
                    {
                        return text.Substring(num + startFrom.Length);
                    }
                    return text.Substring(num);
                }
            }
            return text;
        }
        internal static string SubstringBackwardTo(this string text, string endOn, bool withoutIt = true)
        {
            bool flag = text != null;
            if (flag)
            {
                int num = text.LastIndexOf(endOn);
                bool flag2 = num >= 0;
                if (flag2)
                {
                    if (withoutIt)
                    {
                        return text.Substring(0, num);
                    }
                    return text.Substring(num);
                }
            }
            return text;
        }
        internal static int NextOrPrevIndex<T>(this HashSet<T> l, int index, bool next, bool random)
        {
            bool flag = l.NullOrEmpty<T>();
            int result;
            if (flag)
            {
                result = 0;
            }
            else if (random)
            {
                result = l.IndexOf(l.RandomElement<T>());
            }
            else
            {
                if (next)
                {
                    bool flag2 = index + 1 < l.Count;
                    if (flag2)
                    {
                        index++;
                    }
                    else
                    {
                        index = 0;
                    }
                }
                else
                {
                    bool flag3 = index - 1 >= 0;
                    if (flag3)
                    {
                        index--;
                    }
                    else
                    {
                        index = l.Count - 1;
                    }
                }
                result = index;
            }
            return result;
        }
        internal static object CallMethod(this object obj, string name, object[] param)
        {
            BindingFlags bindingAttr = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            object result;
            if (obj == null)
            {
                result = null;
            }
            else
            {
                MethodInfo method = obj.GetType().GetMethod(name, bindingAttr);
                result = ((method != null) ? method.Invoke(obj, param) : null);
            }
            return result;
        }
        internal static T At<T>(this HashSet<T> l, int index)
        {
            return l.NullOrEmpty<T>() ? default(T) : l.ElementAt(index);
        }
        internal static T At<T>(this List<T> l, int index)
        {
            return l.NullOrEmpty<T>() ? default(T) : l.ElementAt(index);
        }
        internal static int IndexOf<T>(this HashSet<T> l, T val)
        {
            return (l.NullOrEmpty<T>() || val == null) ? 0 : l.FirstIndexOf((T y) => val.Equals(y));
        }
        internal static int NextOrPrevIndex<T>(this List<T> l, int index, bool next, bool random)
        {
            bool flag = l.NullOrEmpty<T>();
            int result;
            if (flag)
            {
                result = 0;
            }
            else if (random)
            {
                result = l.IndexOf(l.RandomElement<T>());
            }
            else
            {
                if (next)
                {
                    bool flag2 = index + 1 < l.Count;
                    if (flag2)
                    {
                        index++;
                    }
                    else
                    {
                        index = 0;
                    }
                }
                else
                {
                    bool flag3 = index - 1 >= 0;
                    if (flag3)
                    {
                        index--;
                    }
                    else
                    {
                        index = l.Count - 1;
                    }
                }
                result = index;
            }
            return result;
        }
        internal static string SubstringTo(this string text, string endOn, bool withoutIt = true)
        {
            bool flag = text != null;
            if (flag)
            {
                int num = text.IndexOf(endOn);
                bool flag2 = num >= 0;
                if (flag2)
                {
                    if (withoutIt)
                    {
                        return text.Substring(0, num);
                    }
                    return text.Substring(0, num + endOn.Length);
                }
            }
            return text;
        }
        internal static string SubstringTo(this string text, string to, int occuranceCount)
        {
            string text2 = text;
            string text3 = "";
            for (int i = 0; i < occuranceCount; i++)
            {
                text3 += text2.SubstringTo(to, false);
                text2 = text2.SubstringFrom(to, true);
            }
            bool flag = text3.Length > 0;
            string result;
            if (flag)
            {
                result = text3.Substring(0, text3.Length - 1);
            }
            else
            {
                result = text3;
            }
            return result;
        }
        internal static string SubstringFrom(this string text, string from, int occuranceCount)
        {
            string text2 = text;
            for (int i = 0; i < occuranceCount; i++)
            {
                text2 = text2.SubstringFrom(from, true);
            }
            return text2;
        }
        internal static string SubstringFrom(this string text, string startFrom, bool withoutIt = true)
        {
            bool flag = text != null;
            if (flag)
            {
                int num = text.IndexOf(startFrom);
                bool flag2 = num >= 0;
                if (flag2)
                {
                    if (withoutIt)
                    {
                        return text.Substring(num + startFrom.Length);
                    }
                    return text.Substring(num);
                }
            }
            return text;
        }
        /// <summary>
        /// 能量条材质
        /// </summary>
        public static readonly Texture2D EnergyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(1f, 0.84f, 0f));
        /// <summary>
        /// 能量条减少材质
        /// </summary>
        public static readonly Texture2D EnergyBarTexReduce = SolidColorMaterials.NewSolidColorTexture(new Color(0.73f, 0.65f, 0.24f));
        /// <summary>
        /// 能量条空材质
        /// </summary>
        public static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(Color.clear);
        /// <summary>
        /// 技能组切换图标
        /// </summary>
        public static readonly Texture2D AbilitySetNext = ContentFinder<Texture2D>.Get("UI/Gizmos/AbilitySet_Next", true);
        /// <summary>
        /// 提升箭头图标
        /// </summary>
        public static readonly Texture2D LiftingArrow2D = ContentFinder<Texture2D>.Get("UI/Gizmos/LiftingArrow", true);
        /// <summary>
        /// 终极雷奥/释天风
        /// </summary>
        public static readonly Texture2D UltimateLeuiOu = ContentFinder<Texture2D>.Get("UI/Gizmos/UltimateLeuiOu", true);
        /// <summary>
        /// 重载图标
        /// </summary>
        public static readonly Texture2D ReloadIcon = ContentFinder<Texture2D>.Get("UI/Gizmos/ReloadIcon", true);
        public static readonly Texture2D RefreshSkillTree2D = ContentFinder<Texture2D>.Get("UI/Gizmos/RefreshSkillTree", true);
        public static readonly Texture2D ReloadDefault2D = ContentFinder<Texture2D>.Get("UI/Gizmos/ReloadDefault", true);
        public static readonly Texture2D ReloadBaak2D = ContentFinder<Texture2D>.Get("UI/Gizmos/ReloadBaak", true);
        /// <summary>
        /// 飞行技能
        /// </summary>
        public static readonly Texture2D Flight2D = ContentFinder<Texture2D>.Get("Ability/Base/Flight", true);
        /// <summary>
        /// 原子分裂
        /// </summary>
        public static readonly Texture2D AtomSplit2D = ContentFinder<Texture2D>.Get("Ability/Base/AtomSplit", true);

        internal static System.Random zufallswert;
    }
}
